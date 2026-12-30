using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using OpsDemo.Shared;

// Vung 0: Tu kham thay cho curl trong Docker HEALTHCHECK
if (args.Contains("--health"))
{
    var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080";
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var r = await probe.GetAsync($"http://localhost:{port}/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("DEMO_");
builder.Configuration.AddCommandLine(args);

var runMode = builder.Configuration["RunMode"] ?? "appsettings.json";

builder.Services.AddHealthChecks();
builder.Services.AddSingleton<FaultState>();
builder.Services.AddSingleton<TaskStore>();
builder.Services.AddHostedService<DemoWorkerService>();

var app = builder.Build();
var logger = app.Logger;
long workCallCount = 0;

app.MapHealthChecks("/health");

app.MapGet("/", () => Results.Ok(new
{
    service = "BackendWorker",
    student = StudentInfo.Mssv,
    runMode,
    processId = Environment.ProcessId,
    machine = Environment.MachineName
}));

app.MapGet("/admin/fault", (FaultState fault) => Results.Ok(fault.Snapshot()));

app.MapPost("/admin/fault", (FaultRequest req, FaultState fault) =>
{
    fault.Set(req.Mode, req.Count, req.DelayMs);
    logger.LogWarning("{Tag} Bat cong tac loi: mode={Mode}, count={Count}, delayMs={DelayMs}",
        StudentInfo.Tag, req.Mode, req.Count, req.DelayMs);
    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        fault = fault.Snapshot()
    });
});

app.MapGet("/api/work", async (FaultState fault, TaskStore store, CancellationToken ct) =>
{
    var callNo = Interlocked.Increment(ref workCallCount);
    var activeFault = fault.Consume();

    logger.LogInformation("{Tag} Nhan GET /api/work lan {CallNo} (loi gia lap: {FaultMode})",
        StudentInfo.Tag, callNo, activeFault.Mode);

    if (activeFault.Mode == "fail")
    {
        return Results.Json(
            new { student = StudentInfo.Mssv, error = "Simulated 503 failure", call = callNo },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    if (activeFault.Mode == "slow")
    {
        await Task.Delay(activeFault.DelayMs, ct);
    }

    return Results.Ok(new
    {
        backend = runMode,
        student = StudentInfo.Mssv,
        processId = Environment.ProcessId,
        machine = Environment.MachineName,
        calls = callNo,
        tasksReceived = store.TotalReceived
    });
});

app.MapPost("/api/tasks", (CreateTaskRequest req, HttpRequest httpReq, FaultState fault, TaskStore store) =>
{
    var key = httpReq.Headers["Idempotency-Key"].FirstOrDefault()?.Trim();
    var displayKey = string.IsNullOrEmpty(key) ? "(khong co)" : key;

    var (result, isReplay) = store.CreateOrReplay(req.JobId, req.Title, key);

    if (isReplay)
    {
        logger.LogInformation(
            "{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo} (TRUNG KHOA - tra lai ket qua cu)",
            StudentInfo.Tag, result.JobId, displayKey, result.TaskNo);
        return Results.Ok(result with { Replay = true });
    }

    logger.LogInformation("{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo}",
        StudentInfo.Tag, result.JobId, displayKey, result.TaskNo);

    var activeFault = fault.Consume();
    if (activeFault.Mode == "lose-reply")
    {
        logger.LogWarning("{Tag} Da xu ly task #{TaskNo} nhung GIA LAP MAT PHAN HOI (tra 500)",
            StudentInfo.Tag, result.TaskNo);
        return Results.Json(
            new { student = StudentInfo.Mssv, error = "Simulated send-omission (lose-reply)", taskNo = result.TaskNo },
            statusCode: StatusCodes.Status500InternalServerError);
    }

    return Results.Created($"/api/tasks/{result.TaskNo}", result);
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

app.Run();
return 0;

public sealed record FaultRequest(string Mode = "none", int Count = 1, int DelayMs = 3000);
public sealed record CreateTaskRequest(int JobId, string Title);

public sealed record BackendTaskResult(
    int TaskNo,
    int JobId,
    string Title,
    string? IdempotencyKey,
    DateTimeOffset CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    bool Replay = false);

public sealed class FaultState
{
    private readonly object _lock = new();
    private string _mode = "none";
    private int _remaining;
    private int _delayMs = 3000;

    public void Set(string mode, int count, int delayMs)
    {
        lock (_lock)
        {
            _mode = string.IsNullOrWhiteSpace(mode) ? "none" : mode.Trim().ToLowerInvariant();
            _remaining = _mode == "none" ? 0 : Math.Max(0, count);
            _delayMs = Math.Max(0, delayMs);
        }
    }

    public (string Mode, int DelayMs) Consume()
    {
        lock (_lock)
        {
            if (_remaining <= 0 || _mode == "none")
                return ("none", 0);

            _remaining--;
            var currentMode = _mode;
            var currentDelay = _delayMs;
            if (_remaining == 0)
                _mode = "none";
            return (currentMode, currentDelay);
        }
    }

    public object Snapshot()
    {
        lock (_lock)
        {
            return new { mode = _mode, remaining = _remaining, delayMs = _delayMs };
        }
    }
}

public sealed class TaskStore
{
    private int _nextTaskNo;
    private readonly ConcurrentQueue<BackendTaskResult> _pending = new();
    private readonly ConcurrentQueue<BackendTaskResult> _all = new();
    private readonly ConcurrentDictionary<string, BackendTaskResult> _idempotency = new(StringComparer.Ordinal);

    public int TotalReceived => _all.Count;

    public (BackendTaskResult Result, bool IsReplay) CreateOrReplay(int jobId, string title, string? key)
    {
        if (!string.IsNullOrEmpty(key) && _idempotency.TryGetValue(key, out var existing))
            return (existing, true);

        var taskNo = Interlocked.Increment(ref _nextTaskNo);
        var result = new BackendTaskResult(taskNo, jobId, title, key, DateTimeOffset.UtcNow);

        if (!string.IsNullOrEmpty(key))
        {
            var stored = _idempotency.GetOrAdd(key, result);
            if (!ReferenceEquals(stored, result))
                return (stored, true);
        }

        _all.Enqueue(result);
        _pending.Enqueue(result);
        return (result, false);
    }

    public int ProcessPending()
    {
        var count = 0;
        while (_pending.TryDequeue(out _))
            count++;
        return count;
    }

    public IReadOnlyList<BackendTaskResult> GetAll() => _all.ToArray();
}

public sealed class DemoWorkerService(TaskStore store, ILogger<DemoWorkerService> logger) : BackgroundService
{
    private int _taskCount;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("{Tag} Worker bat dau. PID={PID}, May={Machine}",
            StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);
        return base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var processed = store.ProcessPending();
                if (processed > 0)
                {
                    _taskCount += processed;
                    logger.LogInformation("{Tag} Xu ly {Count} task, tong {Total} luc {Time}",
                        StudentInfo.Tag, processed, _taskCount, DateTime.Now.ToString("HH:mm:ss"));
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
    }

    public override async Task StopAsync(CancellationToken ct)
    {
        var last = store.ProcessPending();
        _taskCount += last;
        logger.LogInformation(
            "{Tag} Worker dang dung (SIGTERM)... xu ly not {Last} task, da xu ly {TaskCount} task. Tam biet!",
            StudentInfo.Tag, last, _taskCount);
        await base.StopAsync(ct);
    }
}
