using System.Collections.Concurrent;
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; } catch { return 1; }
}
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
var app = builder.Build();
app.MapHealthChecks("/health");
var faults = new ConcurrentQueue<(string Mode,int Count,int Delay)>();
long calls=0, tasksReceived=0, tasksProcessed=0;
var idempotent = new ConcurrentDictionary<string, BackendTaskResult>();
app.MapGet("/", () => $"BackendWorker (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapGet("/api/work", (ILogger<Program> log) => { var n=Interlocked.Increment(ref calls); log.LogInformation("{Tag} Nhan GET /api/work lan {Calls}",StudentInfo.Tag,n); return Results.Ok(new {student=StudentInfo.Mssv,backend=Environment.MachineName,processId=Environment.ProcessId,calls=n,tasksReceived,tasksProcessed}); });
app.MapPost("/admin/fault", (FaultRequest r) => { faults.Enqueue((r.Mode,r.Count,r.DelayMs)); return Results.Ok(r); });
app.MapGet("/api/tasks", () => Results.Ok(new { tasksReceived, tasksProcessed }));
app.MapPost("/api/tasks", async (BackendTask task, HttpRequest request, ILogger<Program> log) => {
    var key=request.Headers["Idempotency-Key"].ToString();
    if (!string.IsNullOrWhiteSpace(key) && idempotent.TryGetValue(key,out var saved)) return Results.Ok(saved with { Replayed=true });
    Interlocked.Increment(ref tasksReceived);
    if (faults.TryDequeue(out var f)) { if(f.Count>1) faults.Enqueue((f.Mode,f.Count-1,f.Delay)); if(f.Mode=="fail") return Results.StatusCode(503); if(f.Mode=="slow") await Task.Delay(f.Delay); if(f.Mode=="lose-reply") { await Task.Delay(50); return Results.StatusCode(500); } }
    await Task.Delay(100); Interlocked.Increment(ref tasksProcessed); var result=new BackendTaskResult(task.JobId,task.Title,true,false); if(!string.IsNullOrWhiteSpace(key)) idempotent[key]=result; log.LogInformation("{Tag} Processed job {JobId}",StudentInfo.Tag,task.JobId); return Results.Ok(result);
});
app.Run();
return 0;
public record FaultRequest(string Mode,int Count=1,int DelayMs=3000);
public record BackendTask(int JobId,string Title);
public record BackendTaskResult(int JobId,string Title,bool Processed,bool Replayed);
