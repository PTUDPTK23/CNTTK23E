using System.Diagnostics;
using System.Text.Json;
using OpsDemo.Shared;

// Tu kham suc khoe cho Docker HEALTHCHECK (khong phu thuoc curl)
if (args.Contains("--health"))
{
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var r = await probe.GetAsync("http://localhost:8080/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

// Cau hinh phan lop: nguon nap SAU thang nguon nap TRUOC
// 1. appsettings.json -> 2. appsettings.Development.json -> 3. DEMO_* -> 4. CommandLine
builder.Configuration.AddEnvironmentVariables("DEMO_");
builder.Configuration.AddCommandLine(args);

var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";

builder.Services.AddHttpClient("Backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
});

var app = builder.Build();

app.MapGet("/health", () => Results.Text("Healthy", "text/plain"));

app.MapGet("/api/config", (IConfiguration config) => Results.Ok(new
{
    student = StudentInfo.Mssv,
    runMode = config["RunMode"] ?? "(chua dat)",
    backendUrl = config["BackendUrl"] ?? "http://localhost:5100",
    machine = Environment.MachineName,
    processId = Environment.ProcessId
}));

app.MapGet("/api/status", async (IHttpClientFactory factory, ILogger<Program> logger, CancellationToken ct) =>
{
    var sw = Stopwatch.StartNew();
    var client = factory.CreateClient("Backend");
    try
    {
        var response = await client.GetAsync("/api/work", ct);
        sw.Stop();
        var body = await response.Content.ReadAsStringAsync(ct);

        logger.LogInformation("{Tag} GET /api/status -> Backend {Status} sau {ElapsedMs} ms (PID={PID})",
            StudentInfo.Tag, (int)response.StatusCode, sw.ElapsedMilliseconds, Environment.ProcessId);

        if (!response.IsSuccessStatusCode)
        {
            return Results.Json(new
            {
                student = StudentInfo.Mssv,
                webapi = Environment.MachineName,
                processId = Environment.ProcessId,
                elapsedMs = sw.ElapsedMilliseconds,
                error = $"Backend tra ma {(int)response.StatusCode}",
                detail = body
            }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        using var doc = JsonDocument.Parse(body);
        return Results.Ok(new
        {
            student = StudentInfo.Mssv,
            webapi = Environment.MachineName,
            processId = Environment.ProcessId,
            elapsedMs = sw.ElapsedMilliseconds,
            backend = doc.RootElement.Clone()
        });
    }
    catch (Exception ex)
    {
        sw.Stop();
        logger.LogWarning(ex, "{Tag} GET /api/status THAT BAI sau {ElapsedMs} ms (PID={PID})",
            StudentInfo.Tag, sw.ElapsedMilliseconds, Environment.ProcessId);
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            webapi = Environment.MachineName,
            processId = Environment.ProcessId,
            elapsedMs = sw.ElapsedMilliseconds,
            error = "Khong ket noi duoc BackendWorker",
            detail = ex.Message
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Logger.LogInformation("{Tag} WebApi khoi dong. PID={PID}, BackendUrl={BackendUrl}",
    StudentInfo.Tag, Environment.ProcessId, backendUrl);

app.Run();
return 0;
