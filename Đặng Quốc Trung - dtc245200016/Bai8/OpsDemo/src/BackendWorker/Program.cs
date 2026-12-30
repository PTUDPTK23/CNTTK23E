if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<TaskStore>();
builder.Services.AddSingleton<FaultSwitch>();
builder.Services.AddHostedService<DemoWorkerService>();
var app = builder.Build();
app.MapHealthChecks("/health");
long calls = 0;
app.MapGet("/", () => $"BackendWorker (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapGet("/api/work", async (FaultSwitch fault, TaskStore store, ILogger<Program> log) =>
{
    var mode = fault.Take();
    if (mode.Mode == "fail") return Results.StatusCode(503);
    if (mode.Mode == "slow") await Task.Delay(mode.DelayMs);
    var count = Interlocked.Increment(ref calls);
    log.LogInformation("{Tag} Nhan GET /api/work lan {Calls}", StudentInfo.Tag, count);
    return Results.Ok(new { student = StudentInfo.Mssv, backend = Environment.MachineName,
        processId = Environment.ProcessId, calls = count, tasksReceived = store.Count, tasksProcessed = store.Processed });
});
app.MapPost("/api/tasks", async (BackendTask task, HttpRequest request, FaultSwitch fault,
    TaskStore store, ILogger<Program> log) =>
{
    var mode = fault.Take();
    if (mode.Mode == "fail") return Results.StatusCode(503);
    if (mode.Mode == "slow") await Task.Delay(mode.DelayMs);
    var key = request.Headers["Idempotency-Key"].ToString();
    var (result, replay) = store.Add(task, key);
    log.LogInformation("{Tag} Nhan job {JobId}, task #{TaskNo}, replay={Replay}",
        StudentInfo.Tag, task.JobId, result.TaskNo, replay);
    if (mode.Mode == "lose-reply")
    {
        log.LogWarning("{Tag} Da luu task #{TaskNo} nhung gia lap mat phan hoi", StudentInfo.Tag, result.TaskNo);
        return Results.StatusCode(500);
    }
    return replay ? Results.Ok(result) : Results.Created($"/api/tasks/{result.TaskNo}", result);
});
app.MapGet("/api/tasks", (TaskStore store) => Results.Ok(new
    { student = StudentInfo.Mssv, count = store.Count, tasks = store.All() }));
app.MapPost("/admin/fault", (FaultRequest request, FaultSwitch fault) =>
{
    fault.Set(request.Mode, request.Count, request.DelayMs);
    return Results.Ok(new { student = StudentInfo.Mssv, fault = request });
});
app.MapDelete("/admin/fault", (FaultSwitch fault) => { fault.Set("none", 0, 0); return Results.NoContent(); });
app.Run();
return 0;

public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record FaultRequest(string Mode, int Count = 1, int DelayMs = 3000);

public sealed class FaultSwitch
{
    private readonly Lock _gate = new();
    private string _mode = "none";
    private int _left, _delayMs;
    public void Set(string mode, int count, int delayMs)
    {
        lock (_gate) { _mode = mode; _left = count; _delayMs = delayMs; }
    }
    public (string Mode, int DelayMs) Take()
    {
        lock (_gate)
        {
            if (_left <= 0 || _mode == "none") return ("none", 0);
            _left--;
            return (_mode, _delayMs);
        }
    }
}

public sealed class TaskStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, BackendTaskResult> _byKey = new();
    private readonly List<(BackendTaskResult Result, bool Done)> _tasks = [];
    public int Count { get { lock (_gate) return _tasks.Count; } }
    public int Processed { get { lock (_gate) return _tasks.Count(t => t.Done); } }
    public (BackendTaskResult Result, bool Replay) Add(BackendTask task, string key)
    {
        lock (_gate)
        {
            if (!string.IsNullOrWhiteSpace(key) && _byKey.TryGetValue(key, out var old))
                return (old with { Replay = true }, true);
            var result = new BackendTaskResult(_tasks.Count + 1, task.JobId, task.Title,
                Environment.MachineName, false);
            _tasks.Add((result, false));
            if (!string.IsNullOrWhiteSpace(key)) _byKey[key] = result;
            return (result, false);
        }
    }
    public int ProcessPending()
    {
        lock (_gate)
        {
            var done = 0;
            for (var i = 0; i < _tasks.Count; i++)
                if (!_tasks[i].Done) { _tasks[i] = (_tasks[i].Result, true); done++; }
            return done;
        }
    }
    public object[] All()
    {
        lock (_gate) return _tasks.Select(t => (object)new
            { t.Result.TaskNo, t.Result.JobId, t.Result.Title, t.Done }).ToArray();
    }
}

public sealed class DemoWorkerService(TaskStore store, IConfiguration config,
    ILogger<DemoWorkerService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        log.LogInformation("{Tag} Worker bat dau. PID={PID}, May={Machine}",
            StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(TimeSpan.FromSeconds(config.GetValue("TaskIntervalSeconds", 5)), ct); }
            catch (OperationCanceledException) { break; }
            var done = store.ProcessPending();
            if (done > 0) log.LogInformation("{Tag} Xu ly {Done} task luc {Time:HH:mm:ss}",
                StudentInfo.Tag, done, DateTime.Now);
        }
    }
    public override async Task StopAsync(CancellationToken ct)
    {
        var last = store.ProcessPending();
        log.LogInformation("{Tag} Worker dung em, xu ly not {Last} task", StudentInfo.Tag, last);
        await base.StopAsync(ct);
    }
}
