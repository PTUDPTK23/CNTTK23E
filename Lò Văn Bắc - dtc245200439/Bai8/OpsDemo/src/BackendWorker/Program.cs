using System.Collections.Concurrent;

if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        var response = await probe.GetAsync("http://localhost:8080/health");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<TaskStore>();
builder.Services.AddSingleton<FaultSwitch>();
builder.Services.AddHostedService<DemoWorkerService>();
builder.Services.Configure<HostOptions>(options =>
    options.ShutdownTimeout = TimeSpan.FromSeconds(8));

var app = builder.Build();
app.MapHealthChecks("/health");
app.MapGet("/", () => $"BackendWorker (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

long calls = 0;
app.MapGet("/api/work", async (TaskStore store, FaultSwitch fault, ILogger<Program> log) =>
{
    var callNumber = Interlocked.Increment(ref calls);
    var f = fault.Take();
    log.LogInformation("{Tag} Nhan GET /api/work lan {Calls} (loi gia lap: {Fault})",
        StudentInfo.Tag, callNumber, f.Mode);
    if (f.Mode == "fail")
        return Results.StatusCode(503);
    if (f.Mode == "slow")
        await Task.Delay(f.DelayMs);

    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        backend = Environment.MachineName,
        processId = Environment.ProcessId,
        calls = callNumber,
        tasksReceived = store.Count,
        tasksProcessed = store.Processed
    });
});

app.MapPost("/api/tasks", async (
    BackendTask task,
    HttpRequest request,
    TaskStore store,
    FaultSwitch fault,
    ILogger<Program> log) =>
{
    var key = request.Headers["Idempotency-Key"].ToString();
    var f = fault.Take();
    if (f.Mode == "fail")
        return Results.StatusCode(503);
    if (f.Mode == "slow")
        await Task.Delay(f.DelayMs);

    var (result, replay) = store.Add(task, key);
    log.LogInformation("{Tag} Nhan POST /api/tasks job={JobId} key={Key} -> task #{TaskNo}{Replay}",
        StudentInfo.Tag,
        task.JobId,
        string.IsNullOrEmpty(key) ? "(khong co)" : key,
        result.TaskNo,
        replay ? " (TRUNG KHOA - tra lai ket qua cu)" : "");

    if (f.Mode == "lose-reply")
    {
        log.LogWarning("{Tag} Da xu ly task #{TaskNo} nhung GIA LAP MAT PHAN HOI (tra 500)",
            StudentInfo.Tag, result.TaskNo);
        return Results.StatusCode(500);
    }
    return replay
        ? Results.Ok(result)
        : Results.Created($"/api/tasks/{result.TaskNo}", result);
});

app.MapGet("/api/tasks", (TaskStore store) => Results.Ok(new
{
    student = StudentInfo.Mssv,
    count = store.Count,
    tasks = store.All()
}));

app.MapPost("/admin/fault", (FaultRequest request, FaultSwitch fault, ILogger<Program> log) =>
{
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

public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record FaultRequest(string Mode, int Count = 1, int DelayMs = 3000);

public sealed class TaskStore
{
    private readonly ConcurrentDictionary<string, BackendTaskResult> _byKey = new();
    private readonly List<(BackendTaskResult Result, bool Done)> _tasks = [];
    private readonly Lock _lock = new();

    public int Count { get { lock (_lock) return _tasks.Count; } }
    public int Processed { get { lock (_lock) return _tasks.Count(task => task.Done); } }

    public (BackendTaskResult Result, bool Replay) Add(BackendTask task, string key)
    {
        lock (_lock)
        {
            if (!string.IsNullOrEmpty(key) && _byKey.TryGetValue(key, out var old))
                return (old with { Replay = true }, true);

            var result = new BackendTaskResult(
                _tasks.Count + 1,
                task.JobId,
                task.Title,
                Environment.MachineName,
                false);
            _tasks.Add((result, false));
            if (!string.IsNullOrEmpty(key))
                _byKey[key] = result;
            return (result, false);
        }
    }

    public int ProcessPending()
    {
        lock (_lock)
        {
            var processed = 0;
            for (var i = 0; i < _tasks.Count; i++)
            {
                if (!_tasks[i].Done)
                {
                    _tasks[i] = (_tasks[i].Result, true);
                    processed++;
                }
            }
            return processed;
        }
    }

    public object[] All()
    {
        lock (_lock)
        {
            return _tasks.Select(task => (object)new
            {
                task.Result.TaskNo,
                task.Result.JobId,
                task.Result.Title,
                task.Done
            }).ToArray();
        }
    }
}

public sealed class FaultSwitch
{
    private readonly Lock _lock = new();
    private string _mode = "none";
    private int _left;
    private int _delayMs;

    public void Set(string mode, int count, int delayMs)
    {
        lock (_lock)
        {
            _mode = mode;
            _left = count;
            _delayMs = delayMs;
        }
    }

    public (string Mode, int DelayMs) Take()
    {
        lock (_lock)
        {
            if (_left <= 0 || _mode == "none")
                return ("none", 0);
            _left--;
            return (_mode, _delayMs);
        }
    }
}

public sealed class DemoWorkerService(
    TaskStore store,
    IConfiguration config,
    ILogger<DemoWorkerService> logger) : BackgroundService
{
    private int _taskCount;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(config.GetValue("TaskIntervalSeconds", 5));
        logger.LogInformation("{Tag} Worker bat dau. PID={PID}, May={Machine}",
            StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var done = store.ProcessPending();
            _taskCount += done;
            if (done > 0)
            {
                logger.LogInformation("{Tag} Xu ly {Done} task, tong {TaskCount} luc {Time:HH:mm:ss}",
                    StudentInfo.Tag, done, _taskCount, DateTime.Now);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        var last = store.ProcessPending();
        _taskCount += last;
        logger.LogInformation("{Tag} Worker dang dung (SIGTERM)... xu ly not {Last} task, da xu ly {TaskCount} task. Tam biet!",
            StudentInfo.Tag, last, _taskCount);
        await base.StopAsync(cancellationToken);
    }
}
