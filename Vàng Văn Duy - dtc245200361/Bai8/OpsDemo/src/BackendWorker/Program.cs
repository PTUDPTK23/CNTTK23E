using OpsDemo.Shared;

if (args.Contains("--health", StringComparer.OrdinalIgnoreCase))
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
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(8));

var app = builder.Build();
app.MapHealthChecks("/health");
app.MapGet("/", () => $"BackendWorker (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

long calls = 0;
app.MapGet("/api/work", async (TaskStore store, FaultSwitch fault, ILogger<Program> log, CancellationToken ct) =>
{
    var call = Interlocked.Increment(ref calls);
    var injected = fault.Take();
    log.LogInformation("{Tag} Nhan GET /api/work lan {Call} mode={Mode}", StudentInfo.Tag, call, injected.Mode);
    if (injected.Mode == "fail") return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    if (injected.Mode == "slow") await Task.Delay(injected.DelayMs, ct);
    return Results.Ok(new BackendWork(StudentInfo.Mssv, Environment.MachineName, Environment.ProcessId,
        call, store.Count, store.Processed));
});

app.MapPost("/admin/fault", (FaultRequest request, FaultSwitch fault) =>
{
    if (string.IsNullOrWhiteSpace(request.Mode))
        return Results.BadRequest(new { error = "mode khong duoc de trong" });
    var mode = request.Mode.Trim().ToLowerInvariant();
    if (mode is not ("none" or "fail" or "slow" or "lose-reply" or "lose reply"))
        return Results.BadRequest(new { error = "mode phai la none, fail, slow hoac lose-reply" });
    if (request.Count < 0 || request.DelayMs is < 0 or > 30_000)
        return Results.BadRequest(new { error = "count va delayMs phai nam trong gioi han hop le" });
    if (mode == "lose reply") mode = "lose-reply";
    fault.Set(mode, request.Count, request.DelayMs);
    return Results.Ok(new { mode, request.Count, request.DelayMs });
});

app.MapPost("/api/tasks", async (BackendTask task, HttpRequest request, TaskStore store, FaultSwitch fault,
    ILogger<Program> log, CancellationToken ct) =>
{
    var injected = fault.Take();
    if (injected.Mode == "fail") return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    if (injected.Mode == "slow") await Task.Delay(injected.DelayMs, ct);

    var key = request.Headers["Idempotency-Key"].ToString();
    var result = store.Add(task, key);
    log.LogInformation("{Tag} Nhan task job={JobId} task={TaskNo} replay={Replay} key={Key}",
        StudentInfo.Tag, result.JobId, result.TaskNo, result.Replay,
        string.IsNullOrWhiteSpace(key) ? "(khong co)" : key);
    if (injected.Mode == "lose-reply")
    {
        log.LogWarning("{Tag} Da luu job={JobId} nhung gia lap mat phan hoi", StudentInfo.Tag, result.JobId);
        return Results.Problem(title: "Phan hoi bi mat sau khi task da duoc luu", statusCode: 500);
    }
    return Results.Json(result, statusCode: result.Replay ? 200 : 201);
});

app.MapGet("/api/tasks", (TaskStore store) => Results.Ok(new { count = store.Count, tasks = store.Snapshot() }));
app.Run();
return 0;

public sealed record BackendWork(string Student, string Backend, int ProcessId, long Calls, int TasksReceived, int TasksProcessed);
public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record FaultRequest(string Mode, int Count, int DelayMs = 0);
