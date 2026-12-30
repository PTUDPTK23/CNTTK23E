using System.Collections.Concurrent;

if (args.Contains("--health"))   // HEALTHCHECK của Docker (xem WebApi/Program.cs vùng 0)
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
var app = builder.Build();
app.MapHealthChecks("/health");
long calls = 0;
app.MapGet("/api/work", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    backend = Environment.MachineName,
    processId = Environment.ProcessId,
    calls = Interlocked.Increment(ref calls),
    tasksReceived = 0,
    tasksProcessed = 0
}));
app.Run();
return 0;
