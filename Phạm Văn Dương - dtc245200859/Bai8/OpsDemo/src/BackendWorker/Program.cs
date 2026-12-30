if (args.Contains("--health"))
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using var response = await client.GetAsync("http://localhost:8080/health");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<TaskStore>();
builder.Services.AddSingleton<FaultSwitch>();
builder.Services.AddHostedService<DemoWorkerService>();
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(8));

var app = builder.Build();
app.MapHealthChecks("/health");
app.MapGet("/", () => $"BackendWorker (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

long calls = 0;
app.MapGet("/api/work", async (TaskStore store, FaultSwitch fault, ILogger<Program> log, CancellationToken ct) =>
{
    var call = Interlocked.Increment(ref calls);
    var (mode, delayMs) = fault.Take();
    log.LogInformation("{Tag} Nhan GET /api/work lan {Calls} (loi gia lap: {Fault})", StudentInfo.Tag, call, mode);
    if (mode == "fail") return Results.StatusCode(503);
    if (mode == "slow") await Task.Delay(delayMs, ct);

    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        backend = Environment.MachineName,
        processId = Environment.ProcessId,
        calls = call,
        tasksReceived = store.Count,
        tasksProcessed = store.Processed
    });
});

app.MapPost("/api/tasks", async (BackendTask task, HttpRequest request, TaskStore store,
    FaultSwitch fault, ILogger<Program> log, CancellationToken ct) =>
{
    var key = request.Headers["Idempotency-Key"].ToString().Trim();
    var (mode, delayMs) = fault.Take();
    if (mode == "fail") return Results.StatusCode(503);
    if (mode == "slow") await Task.Delay(delayMs, ct);

    var result = store.Add(task, key);
    log.LogInformation("{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo}, replay={Replay}",
        StudentInfo.Tag, result.JobId, key, result.TaskNo, result.Replay);
    if (mode == "lose-reply")
    {
        log.LogWarning("{Tag} Da luu task #{TaskNo} nhung GIA LAP MAT PHAN HOI (tra 500)",
            StudentInfo.Tag, result.TaskNo);
        return Results.StatusCode(500);
    }
    return result.Replay ? Results.Ok(result) : Results.Created($"/api/tasks/{result.TaskNo}", result);
});

app.MapGet("/api/tasks", (TaskStore store) =>
{
    var tasks = store.All();
    return Results.Ok(new { student = StudentInfo.Mssv, count = tasks.Length, tasks });
});
app.MapPost("/admin/fault", (FaultRequest request, FaultSwitch fault, ILogger<Program> log) =>
{
    if (request.Mode is not ("fail" or "slow" or "lose-reply") || request.Count < 1 || request.DelayMs < 0)
        return Results.BadRequest(new { student = StudentInfo.Mssv, error = "Cau hinh loi gia lap khong hop le." });

    fault.Set(request.Mode, request.Count, request.DelayMs);
    log.LogWarning("{Tag} BAT loi gia lap: {Mode} x {Count} lan (delay {DelayMs} ms)",
        StudentInfo.Tag, request.Mode, request.Count, request.DelayMs);
    return Results.Ok(new { student = StudentInfo.Mssv, fault = request });
});
app.MapDelete("/admin/fault", (FaultSwitch fault) =>
{
    fault.Set("none", 0, 0);
    return Results.NoContent();
});

app.Run();
return 0;

public sealed class DemoWorkerService(TaskStore store, IConfiguration config, ILogger<DemoWorkerService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(config.GetValue("TaskIntervalSeconds", 5)));
        logger.LogInformation("{Tag} Worker bat dau. PID={PID}, May={Machine}",
            StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);
        while (await timer.WaitForNextTickAsync(ct))
        {
            var count = store.ProcessPending();
            if (count > 0)
                logger.LogInformation("{Tag} Xu ly {Done} task, tong {TaskCount} luc {Time:HH:mm:ss}",
                    StudentInfo.Tag, count, store.Processed, DateTime.Now);
        }
    }

    public override async Task StopAsync(CancellationToken ct)
    {
        await base.StopAsync(ct);
        var remaining = store.ProcessPending();
        logger.LogInformation("{Tag} Worker dang dung (SIGTERM)... xu ly not {Last} task, da xu ly {TaskCount} task. Tam biet!",
            StudentInfo.Tag, remaining, store.Processed);
    }
}

public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record FaultRequest(string Mode, int Count = 1, int DelayMs = 3000);

public sealed class TaskStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, BackendTaskResult> _byKey = new(StringComparer.Ordinal);
    private readonly List<BackendTaskResult> _tasks = [];
    private int _processed;

    public int Count { get { lock (_gate) return _tasks.Count; } }
    public int Processed { get { lock (_gate) return _processed; } }

    public BackendTaskResult Add(BackendTask task, string key)
    {
        lock (_gate)
        {
            if (key.Length > 0 && _byKey.TryGetValue(key, out var original))
                return original with { Replay = true };

            var result = new BackendTaskResult(_tasks.Count + 1, task.JobId, task.Title, Environment.MachineName, false);
            _tasks.Add(result);
            if (key.Length > 0) _byKey.Add(key, result);
            return result;
        }
    }

    public int ProcessPending()
    {
        lock (_gate)
        {
            var remaining = _tasks.Count - _processed;
            _processed = _tasks.Count;
            return remaining;
        }
    }

    public object[] All()
    {
        lock (_gate)
            return _tasks.Select(task => (object)new { task.TaskNo, task.JobId, task.Title,
                Done = task.TaskNo <= _processed }).ToArray();
    }
}

public sealed class FaultSwitch
{
    private readonly Lock _gate = new();
    private string _mode = "none";
    private int _remaining;
    private int _delayMs;

    public void Set(string mode, int count, int delayMs)
    {
        lock (_gate)
        {
            _mode = mode;
            _remaining = count;
            _delayMs = delayMs;
        }
    }

    public (string Mode, int DelayMs) Take()
    {
        lock (_gate)
        {
            if (_remaining == 0) return ("none", 0);
            _remaining--;
            return (_mode, _delayMs);
        }
    }
}
