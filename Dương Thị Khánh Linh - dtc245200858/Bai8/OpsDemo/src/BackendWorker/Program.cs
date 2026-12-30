using System.Collections.Concurrent;
using OpsDemo.Shared;

if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<FaultState>();
var app = builder.Build();
app.MapGet("/health", () => Results.Ok(new { status = "Healthy", student = StudentInfo.Mssv }));
app.MapGet("/api/work", async (FaultState state, CancellationToken ct) =>
{
    var call = Interlocked.Increment(ref state.Calls);
    var mode = state.TakeMode();
    Console.WriteLine($"{StudentInfo.Tag} Nhan GET /api/work lan {call} (loi gia lap: {mode})");
    if (mode == "slow") await Task.Delay(3000, ct);
    if (mode == "fail") return Results.StatusCode(503);
    return Results.Ok(new { backend = Environment.MachineName, processId = Environment.ProcessId, calls = call, tasksReceived = state.Tasks.Count });
});
app.MapPost("/admin/fault", (FaultRequest input, FaultState state) =>
{
    state.Set(input.Mode, Math.Clamp(input.Count, 0, 20));
    return Results.Ok(new { student = StudentInfo.Mssv, mode = input.Mode, remaining = input.Count });
});
app.MapGet("/api/tasks", (FaultState state) => Results.Ok(new { count = state.Tasks.Count, tasks = state.Tasks.Values.OrderBy(t => t.TaskNo) }));
app.MapPost("/api/tasks", async (TaskRequest input, HttpRequest request, FaultState state, CancellationToken ct) =>
{
    var key = request.Headers["Idempotency-Key"].FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(key) && state.Keys.TryGetValue(key, out var cached)) return Results.Ok(new { cached.TaskNo, cached.JobId, replay = true });
    var n = Interlocked.Increment(ref state.TaskNo);
    var task = new TaskResult(n, input.JobId, key);
    state.Tasks[n] = task;
    Console.WriteLine($"{StudentInfo.Tag} Nhan POST /api/tasks job={input.JobId} key={(key ?? "(khong co)")} -> task #{n}");
    if (!string.IsNullOrWhiteSpace(key)) state.Keys.TryAdd(key, task);
    if (state.TakeMode() == "lose-reply")
    {
        Console.WriteLine($"{StudentInfo.Tag} Da xu ly task #{n} nhung GIA LAP MAT PHAN HOI");
        return Results.StatusCode(500);
    }
    await Task.CompletedTask;
    return Results.Created($"/api/tasks/{n}", task);
});
app.Run();
return 0;

record FaultRequest(string Mode, int Count);
record TaskRequest(string JobId);
record TaskResult(int TaskNo, string JobId, string? IdempotencyKey);
sealed class FaultState
{
    private int _remaining;
    private string _mode = "none";
    public int Calls;
    public int TaskNo;
    public ConcurrentDictionary<int, TaskResult> Tasks { get; } = new();
    public ConcurrentDictionary<string, TaskResult> Keys { get; } = new();
    public void Set(string mode, int count) { _mode = mode; _remaining = count; }
    public string TakeMode() { if (Interlocked.Decrement(ref _remaining) >= 0) return _mode; return "none"; }
}
