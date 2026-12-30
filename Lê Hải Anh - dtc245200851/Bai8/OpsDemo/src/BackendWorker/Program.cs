var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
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
