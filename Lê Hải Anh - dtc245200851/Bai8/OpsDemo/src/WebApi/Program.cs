using System.Diagnostics;
var builder = WebApplication.CreateBuilder(args);
var backendUrl = "http://localhost:5100";
builder.Services.AddHttpClient("Backend", c => c.BaseAddress = new Uri(backendUrl));
var app = builder.Build();
app.MapGet("/api/status", async (IHttpClientFactory factory, CancellationToken ct) =>
{
    var sw = Stopwatch.StartNew();
    var backend = await factory.CreateClient("Backend").GetFromJsonAsync<object>("/api/work", ct);
    return Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName, elapsedMs = sw.ElapsedMilliseconds, backend });
});
app.Run();
