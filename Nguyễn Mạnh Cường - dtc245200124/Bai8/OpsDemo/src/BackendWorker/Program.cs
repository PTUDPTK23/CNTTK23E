using System.Collections.Concurrent;
using OpsDemo.Shared;

// Vung 0: tu kham thay cho curl trong HEALTHCHECK (image aspnet khong co curl)
if (args.Contains("--health"))
{
    var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080";
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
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

app.MapHealthChecks("/health");

app.MapGet("/", () => Results.Ok(new
{
    service = "BackendWorker",
    student = StudentInfo.Mssv,
    processId = Environment.ProcessId,
    machine = Environment.MachineName
}));

app.MapGet("/admin/fault", (FaultSwitch faults) => Results.Ok(faults.Snapshot()));

app.MapPost("/admin/fault", (FaultRequest req, FaultSwitch faults, ILogger<Program> logger) =>
{
    faults.Configure(req.Mode, req.Count, req.DelayMs ?? 3000);
    logger.LogWarning("{Tag} Bat cong tac loi: mode={Mode}, count={Count}, delayMs={DelayMs}",
        StudentInfo.Tag, req.Mode, req.Count, req.DelayMs ?? 3000);
    return Results.Ok(faults.Snapshot());
});

app.MapGet("/api/work", async (FaultSwitch faults, TaskStore store, ILogger<Program> logger, CancellationToken ct) =>
{
    var callNo = store.NextCall();
    var fault = faults.Consume();
    logger.LogInformation("{Tag} Nhan GET /api/work lan {CallNo} (loi gia lap: {Mode})",
        StudentInfo.Tag, callNo, fault.Mode);

    if (fault.Mode == "fail")
    {
        return Results.Json(
            new { student = StudentInfo.Mssv, error = "Loi gia lap 503", callNo },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    if (fault.Mode == "slow")
    {
        await Task.Delay(fault.DelayMs, ct);
    }

    var mode = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true"
        ? "container"
        : "vm";

    return Results.Ok(new
    {
        backend = mode,
        processId = Environment.ProcessId,
        calls = callNo,
        tasksReceived = store.Count
    });
});

app.MapPost("/api/tasks", (
    CreateTaskRequest req,
    HttpRequest httpRequest,
    FaultSwitch faults,
    TaskStore store,
    ILogger<Program> logger) =>
{
    var key = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
    var keyLabel = string.IsNullOrWhiteSpace(key) ? "(khong co)" : key;

    if (!string.IsNullOrWhiteSpace(key) && store.TryGetByKey(key, out var existing))
    {
        logger.LogInformation("{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo} (TRUNG KHOA - tra lai ket qua cu)",
            StudentInfo.Tag, existing.JobId, key, existing.TaskNo);
        return Results.Ok(existing with { Replay = true });
    }

    var created = store.AddTask(req.JobId, req.Title, key);
    logger.LogInformation("{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo}",
        StudentInfo.Tag, created.JobId, keyLabel, created.TaskNo);

    var fault = faults.Consume();
    if (fault.Mode == "lose-reply")
    {
        logger.LogWarning("{Tag} Da xu ly task #{TaskNo} nhung GIA LAP MAT PHAN HOI (tra 500)",
            StudentInfo.Tag, created.TaskNo);
        return Results.Json(
            new { student = StudentInfo.Mssv, error = "Gia lap mat phan hoi (send-omission)", taskNo = created.TaskNo },
            statusCode: StatusCodes.Status500InternalServerError);
    }

    if (fault.Mode == "fail")
    {
        return Results.Json(
            new { student = StudentInfo.Mssv, error = "Loi gia lap 503" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    return Results.Created($"/api/tasks/{created.TaskNo}", created);
});

app.MapGet("/api/tasks", (TaskStore store) => Results.Ok(new
{
    student = StudentInfo.Mssv,
    count = store.Count,
    tasks = store.GetAll()
}));

app.MapDelete("/api/tasks", (TaskStore store, FaultSwitch faults) =>
{
    store.Reset();
    faults.Configure("none", 0, 0);
    return Results.Ok(new { student = StudentInfo.Mssv, reset = true });
});

app.Run();
return 0;

public sealed record FaultRequest(string Mode, int Count, int? DelayMs);
public sealed record CreateTaskRequest(int JobId, string Title);
public sealed record BackendTaskResult(
    int TaskNo,
    int JobId,
    string Title,
    string? IdempotencyKey,
    bool Replay,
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
            _mode = string.IsNullOrWhiteSpace(mode) ? "none" : mode.Trim().ToLowerInvariant();
            _remaining = Math.Max(0, count);
            _delayMs = Math.Max(0, delayMs);
            if (_remaining == 0) _mode = "none";
        }
    }

    public (string Mode, int DelayMs) Consume()
    {
        lock (_lock)
        {
            if (_remaining <= 0 || _mode == "none") return ("none", 0);
            var active = (_mode, _delayMs);
            _remaining--;
            if (_remaining == 0) _mode = "none";
            return active;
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
    private int _calls;
    private int _nextTaskNo;
    private readonly ConcurrentQueue<BackendTaskResult> _pending = new();
    private readonly ConcurrentQueue<BackendTaskResult> _all = new();
    private readonly ConcurrentDictionary<string, BackendTaskResult> _byKey = new();

    public int NextCall() => Interlocked.Increment(ref _calls);
    public int Count => _all.Count;

    public bool TryGetByKey(string key, out BackendTaskResult result) =>
        _byKey.TryGetValue(key, out result!);

    public BackendTaskResult AddTask(int jobId, string title, string? key)
    {
        var taskNo = Interlocked.Increment(ref _nextTaskNo);
        var item = new BackendTaskResult(
            taskNo,
            jobId,
            title,
            string.IsNullOrWhiteSpace(key) ? null : key,
            Replay: false,
            DateTimeOffset.UtcNow);

        _all.Enqueue(item);
        _pending.Enqueue(item);
        if (!string.IsNullOrWhiteSpace(key))
        {
            _byKey[key] = item;
        }
        return item;
    }

    public int ProcessPending()
    {
        var count = 0;
        while (_pending.TryDequeue(out _))
        {
            count++;
        }
        return count;
    }

    public IReadOnlyList<BackendTaskResult> GetAll() => _all.ToArray();

    public void Reset()
    {
        while (_pending.TryDequeue(out _)) { }
        while (_all.TryDequeue(out _)) { }
        _byKey.Clear();
        Interlocked.Exchange(ref _nextTaskNo, 0);
    }
}

public sealed class DemoWorkerService(TaskStore store, ILogger<DemoWorkerService> logger) : BackgroundService
{
    private int _taskCount;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("{Tag} Worker bat dau. PID={Pid}, May={Machine}",
            StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var processed = store.ProcessPending();
                if (processed > 0)
                {
                    _taskCount += processed;
                    logger.LogInformation("{Tag} Xu ly {Count} task, tong {Total} luc {Time:HH:mm:ss}",
                        StudentInfo.Tag, processed, _taskCount, DateTime.Now);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // dung binh thuong khi nhan SIGTERM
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
