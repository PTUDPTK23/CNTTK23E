using System.Collections.Concurrent;
using OpsDemo.Shared;

// Tu kham suc khoe cho Docker HEALTHCHECK (khong phu thuoc curl)
if (args.Contains("--health"))
{
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var r = await probe.GetAsync("http://localhost:8080/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<FaultState>();
builder.Services.AddSingleton<TaskStore>();
builder.Services.AddHostedService<DemoWorkerService>();

var app = builder.Build();

app.MapHealthChecks("/health");

// Cong tac loi de mo phong fail (503), slow (timeout), lose-reply (xu ly xong roi tra 500)
app.MapPost("/admin/fault", (FaultRequest req, FaultState fault, ILogger<Program> logger) =>
{
    var mode = (req.Mode ?? "none").Trim().ToLowerInvariant();
    var count = Math.Max(0, req.Count);
    var delayMs = req.DelayMs > 0 ? req.DelayMs : 3000;
    fault.Set(mode, count, delayMs);

    logger.LogWarning(
        "{Tag} Bat cong tac loi: mode={Mode}, count={Count}, delayMs={DelayMs} (PID={PID})",
        StudentInfo.Tag, mode, count, delayMs, Environment.ProcessId);

    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        mode,
        count,
        delayMs
    });
});

app.MapGet("/api/work", async (TaskStore store, FaultState fault, ILogger<Program> logger, CancellationToken ct) =>
{
    var callNo = store.IncrementCalls();
    var activeFault = fault.ConsumeNext();

    logger.LogInformation(
        "{Tag} Nhan GET /api/work lan {CallNo} (loi gia lap: {FaultMode}, PID={PID})",
        StudentInfo.Tag, callNo, activeFault.Mode, Environment.ProcessId);

    if (activeFault.Mode == "fail")
    {
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            error = "Gia lap loi tam thoi (fail)",
            callNo
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    if (activeFault.Mode == "slow")
    {
        await Task.Delay(activeFault.DelayMs, ct);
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

// POST /api/tasks: ho tro Idempotency-Key chong tao trung khi client retry
app.MapPost("/api/tasks", (
    CreateTaskRequest req,
    HttpRequest httpRequest,
    TaskStore store,
    FaultState fault,
    ILogger<Program> logger) =>
{
    var key = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
    var hasKey = !string.IsNullOrWhiteSpace(key);
    var keyLabel = hasKey ? key! : "(khong co)";

    if (hasKey && store.TryGetByKey(key!, out var existing))
    {
        logger.LogInformation(
            "{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo} (TRUNG KHOA - tra lai ket qua cu)",
            StudentInfo.Tag, req.JobId, keyLabel, existing.TaskNo);

        return Results.Ok(existing with { Replay = true });
    }

    var created = store.AddTask(req.JobId, req.Title, hasKey ? key : null);
    logger.LogInformation(
        "{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo}",
        StudentInfo.Tag, req.JobId, keyLabel, created.TaskNo);

    var activeFault = fault.ConsumeNext();
    if (activeFault.Mode == "lose-reply")
    {
        logger.LogWarning(
            "{Tag} Da xu ly task #{TaskNo} nhung GIA LAP MAT PHAN HOI (tra 500)",
            StudentInfo.Tag, created.TaskNo);
        return Results.StatusCode(StatusCodes.Status500InternalServerError);
    }

    return Results.Json(created, statusCode: StatusCodes.Status201Created);
});

app.MapGet("/api/tasks", (TaskStore store) =>
{
    var items = store.GetAll();
    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        count = items.Count,
        tasks = items
    });
});

app.Logger.LogInformation("{Tag} BackendWorker khoi dong. PID={PID}, May={Machine}",
    StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);

app.Run();
return 0;

public sealed record FaultRequest(string? Mode, int Count = 1, int DelayMs = 3000);
public sealed record CreateTaskRequest(int JobId, string Title);

public sealed record BackendTaskResult(
    int TaskNo,
    int JobId,
    string Title,
    string? IdempotencyKey,
    bool Replay,
    DateTimeOffset CreatedAt);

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
            _mode = count > 0 ? mode : "none";
            _remaining = count;
            _delayMs = delayMs;
        }
    }

    public (string Mode, int DelayMs) ConsumeNext()
    {
        lock (_lock)
        {
            if (_remaining <= 0 || _mode == "none")
                return ("none", 0);

            _remaining--;
            var mode = _mode;
            var delay = _delayMs;
            if (_remaining == 0) _mode = "none";
            return (mode, delay);
        }
    }
}

public sealed class TaskStore
{
    private int _calls;
    private int _nextTaskNo;
    private readonly ConcurrentQueue<int> _pending = new();
    private readonly ConcurrentDictionary<string, BackendTaskResult> _idempotencyKeys = new();
    private readonly List<BackendTaskResult> _tasks = [];
    private readonly object _lock = new();

    public int IncrementCalls() => Interlocked.Increment(ref _calls);
    public int Count { get { lock (_lock) return _tasks.Count; } }

    public bool TryGetByKey(string key, out BackendTaskResult result) =>
        _idempotencyKeys.TryGetValue(key, out result!);

    public BackendTaskResult AddTask(int jobId, string title, string? key)
    {
        var taskNo = Interlocked.Increment(ref _nextTaskNo);
        var item = new BackendTaskResult(taskNo, jobId, title, key, Replay: false, DateTimeOffset.UtcNow);
        lock (_lock)
        {
            _tasks.Add(item);
        }
        if (key is not null)
        {
            _idempotencyKeys[key] = item;
        }
        _pending.Enqueue(taskNo);
        return item;
    }

    public List<BackendTaskResult> GetAll()
    {
        lock (_lock) return [.. _tasks];
    }

    public int ProcessPending()
    {
        var count = 0;
        while (_pending.TryDequeue(out _)) count++;
        return count;
    }
}

public sealed class DemoWorkerService(
    TaskStore store,
    ILogger<DemoWorkerService> logger) : BackgroundService
{
    private int _taskCount;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("{Tag} Worker bat dau. PID={PID}, May={Machine}",
            StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var processed = store.ProcessPending();
                _taskCount += processed;
                logger.LogInformation("{Tag} Xu ly {Count} task, tong {Total} luc {Time}",
                    StudentInfo.Tag, processed, _taskCount, DateTime.Now.ToString("HH:mm:ss"));
            }
        }
        catch (OperationCanceledException)
        {
            // Binh thuong khi nhan SIGTERM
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
