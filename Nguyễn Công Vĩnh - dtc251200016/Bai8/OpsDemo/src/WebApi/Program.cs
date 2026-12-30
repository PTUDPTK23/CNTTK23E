// ===== Bài 8 – WebApi, Bước O4: cấu hình phân lớp =====
using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// ---- Cấu hình phân lớp ----
// Biến môi trường có tiền tố DEMO_ (DEMO_RunMode=... -> khóa RunMode)
builder.Configuration.AddEnvironmentVariables("DEMO_");
// Nguồn thêm SAU sẽ thắng, nên nạp lại dòng lệnh để nó vẫn mạnh nhất
builder.Configuration.AddCommandLine(args);

var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = builder.Configuration["RunMode"] ?? "(khong co)";

builder.Services.AddHttpClient("Backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
});

var app = builder.Build();
app.Logger.LogInformation("{Tag} WebApi khoi dong. RunMode={RunMode}, BackendUrl={BackendUrl}, May={Machine}",
    StudentInfo.Tag, runMode, backendUrl, Environment.MachineName);

app.MapGet("/", () => $"WebApi (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

// Xem cấu hình đang có hiệu lực
app.MapGet("/api/config", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    runMode,
    backendUrl,
    machine = Environment.MachineName
}));

// GET /api/status: gọi Backend /api/work, đo thời gian
app.MapGet("/api/status", async (IHttpClientFactory factory, CancellationToken ct) =>
{
    var http = factory.CreateClient("Backend");
    var sw = Stopwatch.StartNew();
    try
    {
        var backend = await http.GetFromJsonAsync<BackendWork>("/api/work", ct);
        return Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName, elapsedMs = sw.ElapsedMilliseconds, backend });
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
        return Results.Problem(
            title: "Backend khong tra loi",
            detail: $"Sau {sw.ElapsedMilliseconds} ms. Loi: {ex.GetType().Name}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();

// Hình dạng dữ liệu Backend trả về
public sealed record BackendWork(string Student, string Backend, int ProcessId, long Calls, int TasksReceived, int TasksProcessed);
