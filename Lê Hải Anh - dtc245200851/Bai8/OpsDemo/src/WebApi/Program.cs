using System.Diagnostics;
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("DEMO_");
// Nguồn thêm SAU sẽ thắng. Nạp lại đối số dòng lệnh để nó vẫn là nguồn ưu tiên cao nhất.

builder.Configuration.AddCommandLine(args);

var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = builder.Configuration["RunMode"] ?? "(khong co)";


builder.Services.AddHttpClient("Backend", c => c.BaseAddress = new Uri(backendUrl));
var app = builder.Build();
app.MapGet("/api/config", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    runMode,
    backendUrl,
    machine = Environment.MachineName
}));

app.MapGet("/api/status", async (IHttpClientFactory factory, CancellationToken ct) =>
{
    var sw = Stopwatch.StartNew();
    var backend = await factory.CreateClient("Backend").GetFromJsonAsync<object>("/api/work", ct);
    return Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName, elapsedMs = sw.ElapsedMilliseconds, backend });
});
app.Run();
