using System.Collections.Concurrent;
using OpsDemo;

// Tu kham suc khoe cho Docker HEALTHCHECK (thay cho curl)
if (args.Contains("--health"))
{
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';')[0] ?? "8080";
        var r = await probe.GetAsync($"http://localhost:{port}/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<FaultSwitch>();
builder.Services.AddSingleton<TaskStore>();
builder.Services.AddHostedService<DemoWorkerService>();

var app = builder.Build();

var workCalls = 0;

app.MapHealthChecks("/health");

app.MapGet("/", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    service = "OpsDemo.BackendWorker",
    machine = Environment.MachineName,
    processId = Environment.ProcessId
}));

app.MapPost("/admin/fault", (FaultRequest req, FaultSwitch faultSwitch, ILogger<Program> logger) =>
{
    var mode = string.IsNullOrWhiteSpace(req.Mode) ? "none" : req.Mode.Trim().ToLowerInvariant();
    var count = mode == "none" ? 0 : Math.Max(0, req.Count ?? 1);
    var delayMs = Math.Max(0, req.DelayMs ?? 3000);

    faultSwitch.Configure(mode, count, delayMs);

    logger.LogWarning(
        "{Tag} Cong tac loi: mode={Mode}, count={Count}, delayMs={DelayMs}",
        StudentInfo.Tag, mode, count, delayMs);

    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        mode,
        count,
        delayMs
    });
});

app.MapGet("/api/work", async (FaultSwitch faultSwitch, TaskStore store, ILogger<Program> logger, CancellationToken ct) =>
{
    var callNo = Interlocked.Increment(ref workCalls);
    var (activeMode, delayMs) = faultSwitch.Consume();

    logger.LogInformation(
        "{Tag} Nhan GET /api/work lan {CallNo} (loi gia lap: {Mode})",
        StudentInfo.Tag, callNo, activeMode);

    if (activeMode == "fail")
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    if (activeMode == "slow")
    {
        await Task.Delay(delayMs, ct);
    }

    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        backend = Environment.MachineName,
        processId = Environment.ProcessId,
        calls = callNo,
        tasksReceived = store.Count
    });
});

app.MapPost("/api/tasks", async (
    HttpRequest httpRequest,
    CreateTaskRequest req,
    FaultSwitch faultSwitch,
    TaskStore store,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    var rawKey = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
    var key = string.IsNullOrWhiteSpace(rawKey) ? null : rawKey.Trim();
    var displayKey = key ?? "(khong co)";

    if (key is not null && store.TryGetByKey(key, out var existing))
    {
        logger.LogInformation(
            "{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo} (TRUNG KHOA - tra lai ket qua cu)",
            StudentInfo.Tag, req.JobId, key, existing.TaskNo);

        return Results.Ok(new
        {
            student = StudentInfo.Mssv,
            taskNo = existing.TaskNo,
            jobId = existing.JobId,
            idempotencyKey = key,
            replay = true
        });
    }

    var created = store.AddTask(req.JobId, req.Title ?? $"Task cho job {req.JobId}", key);

    logger.LogInformation(
        "{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo}",
        StudentInfo.Tag, req.JobId, displayKey, created.TaskNo);

    var (activeMode, delayMs) = faultSwitch.Consume();

    if (activeMode == "lose-reply")
    {
        logger.LogWarning(
            "{Tag} Da xu ly task #{TaskNo} nhung GIA LAP MAT PHAN HOI (tra 500)",
            StudentInfo.Tag, created.TaskNo);
        return Results.StatusCode(StatusCodes.Status500InternalServerError);
    }

    if (activeMode == "fail")
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    if (activeMode == "slow")
    {
        await Task.Delay(delayMs, ct);
    }

    return Results.Json(new
    {
        student = StudentInfo.Mssv,
        taskNo = created.TaskNo,
        jobId = created.JobId,
        idempotencyKey = displayKey,
        replay = false
    }, statusCode: StatusCodes.Status201Created);
});

app.MapGet("/api/tasks", (TaskStore store) =>
{
    var tasks = store.GetAll();
    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        count = tasks.Count,
        tasks
    });
});

await app.RunAsync();
return 0;

public sealed record FaultRequest(string? Mode, int? Count, int? DelayMs);
public sealed record CreateTaskRequest(int JobId, string? Student, string? Title);

public sealed record BackendTaskRecord(
    int TaskNo,
    int JobId,
    string Title,
    string? IdempotencyKey,
    DateTimeOffset CreatedAt);

public sealed class FaultSwitch
{
    private readonly object _lock = new();
    private string _mode = "none";
    private int _remaining;
    private int _delayMs = 3000;

    public void Configure(string mode, int count, int delayMs)
    {
        lock (_lock)
        {
            _mode = mode;
            _remaining = count;
            _delayMs = delayMs;
        }
    }

    public (string Mode, int DelayMs) Consume()
    {
        lock (_lock)
        {
            if (_mode == "none" || _remaining <= 0)
            {
                _mode = "none";
                _remaining = 0;
                return ("none", 0);
            }

            var currentMode = _mode;
            var currentDelay = _delayMs;
            _remaining--;
            if (_remaining <= 0)
            {
                _mode = "none";
            }
            return (currentMode, currentDelay);
        }
    }
}

public sealed class TaskStore
{
    private readonly object _lock = new();
    private readonly List<BackendTaskRecord> _tasks = [];
    private readonly ConcurrentDictionary<string, BackendTaskRecord> _byKey = new();
    private int _processedCount;

    public int Count
    {
        get { lock (_lock) return _tasks.Count; }
    }

    public bool TryGetByKey(string key, out BackendTaskRecord record)
        => _byKey.TryGetValue(key, out record!);

    public BackendTaskRecord AddTask(int jobId, string title, string? key)
    {
        lock (_lock)
        {
            var taskNo = _tasks.Count + 1;
            var rec = new BackendTaskRecord(taskNo, jobId, title, key, DateTimeOffset.Now);
            _tasks.Add(rec);
            if (key is not null)
            {
                _byKey[key] = rec;
            }
            return rec;
        }
    }

    public int ProcessPending()
    {
        lock (_lock)
        {
            var pending = _tasks.Count - _processedCount;
            if (pending > 0)
            {
                _processedCount = _tasks.Count;
            }
            return pending;
        }
    }

    public IReadOnlyList<BackendTaskRecord> GetAll()
    {
        lock (_lock)
        {
            return _tasks.ToList();
        }
    }
}

public sealed class DemoWorkerService(TaskStore store, ILogger<DemoWorkerService> logger) : BackgroundService
{
    private int _taskCount;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "{Tag} Worker bat dau. PID={PID}, May={Machine}",
            StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var n = store.ProcessPending();
                if (n > 0)
                {
                    _taskCount += n;
                    logger.LogInformation(
                        "{Tag} Xu ly {Count} task, tong {Total} luc {Time}",
                        StudentInfo.Tag, n, _taskCount, DateTime.Now.ToString("HH:mm:ss"));
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on graceful shutdown
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        var last = store.ProcessPending();
        _taskCount += last;
        logger.LogInformation(
            "{Tag} Worker dang dung (SIGTERM)... xu ly not {Last} task, da xu ly {TaskCount} task. Tam biet!",
            StudentInfo.Tag, last, _taskCount);
        await base.StopAsync(cancellationToken);
    }
}
