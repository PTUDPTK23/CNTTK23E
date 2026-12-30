using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpsDemo;
using Polly;

// Vung 0: Tu kham suc khoe cho Docker HEALTHCHECK (thay cho curl)
if (args.Contains("--health"))
{
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';')[0] ?? "8080";
        var r = await probe.GetAsync($"http://localhost:{port}/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

// Vung 1: Cau hinh phan lop (appsettings.json < Development < DEMO_* < dong lenh)
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("DEMO_");
builder.Configuration.AddCommandLine(args);

var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";

// Vung 2: Health check hai muc (/health va /health/ready)
builder.Services.AddHttpClient("BackendHealth", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    client.Timeout = TimeSpan.FromSeconds(2);
});

builder.Services.AddHealthChecks()
    .AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);

// Vung 3: HttpClient co timeout + retry (KHONG dat client.Timeout = 5s)
ILogger? retryLogger = null;
builder.Services.AddHttpClient("Backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
})
.AddStandardResilienceHandler(options =>
{
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
    options.Retry.MaxRetryAttempts = 3;
    options.Retry.BackoffType = DelayBackoffType.Exponential;
    options.Retry.Delay = TimeSpan.FromSeconds(1); // ~1, 2, 4 s
    options.Retry.UseJitter = true;
    options.Retry.OnRetry = retryArgs =>
    {
        var reason = retryArgs.Outcome.Exception?.GetType().Name
            ?? $"HTTP {(int?)retryArgs.Outcome.Result?.StatusCode}";
        retryLogger?.LogWarning(
            "{Tag} Thu lai lan {Attempt} sau {DelayMs} ms. Ly do: {Reason}",
            StudentInfo.Tag,
            retryArgs.AttemptNumber + 1,
            (int)retryArgs.RetryDelay.TotalMilliseconds,
            reason);
        return ValueTask.CompletedTask;
    };
});

var app = builder.Build();
retryLogger = app.Logger;

var jobSeq = 0;

app.Logger.LogInformation(
    "{Tag} WebApi khoi dong. PID={PID}, May={Machine}, RunMode={RunMode}, BackendUrl={BackendUrl}",
    StudentInfo.Tag,
    Environment.ProcessId,
    Environment.MachineName,
    app.Configuration["RunMode"] ?? "appsettings.json",
    backendUrl);

// Health check endpoints
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.MapGet("/", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    service = "OpsDemo.WebApi",
    machine = Environment.MachineName,
    processId = Environment.ProcessId
}));

app.MapGet("/api/config", (IConfiguration config) => Results.Ok(new
{
    student = StudentInfo.Mssv,
    runMode = config["RunMode"] ?? "appsettings.json",
    backendUrl = config["BackendUrl"] ?? "http://localhost:5100",
    machine = Environment.MachineName
}));

app.MapGet("/api/status", async (IHttpClientFactory httpFactory, ILogger<Program> logger, CancellationToken ct) =>
{
    var sw = Stopwatch.StartNew();
    try
    {
        var client = httpFactory.CreateClient("Backend");
        using var response = await client.GetAsync("/api/work", ct);
        sw.Stop();

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError(
                "{Tag} GET /api/status THAT BAI: Backend tra {Status} sau {ElapsedMs} ms",
                StudentInfo.Tag, (int)response.StatusCode, sw.ElapsedMilliseconds);

            return Results.Json(new
            {
                student = StudentInfo.Mssv,
                webapi = Environment.MachineName,
                elapsedMs = sw.ElapsedMilliseconds,
                error = "Da thu toi da 4 lan nhung Backend van loi",
                backendStatus = (int)response.StatusCode
            }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var backendJson = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        logger.LogInformation(
            "{Tag} GET /api/status -> Backend 200 sau {ElapsedMs} ms",
            StudentInfo.Tag, sw.ElapsedMilliseconds);

        return Results.Ok(new
        {
            student = StudentInfo.Mssv,
            webapi = Environment.MachineName,
            elapsedMs = sw.ElapsedMilliseconds,
            backend = backendJson
        });
    }
    catch (Exception ex)
    {
        sw.Stop();
        logger.LogError(
            "{Tag} GET /api/status THAT BAI sau {ElapsedMs} ms: {Error}",
            StudentInfo.Tag, sw.ElapsedMilliseconds, ex.Message);

        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            webapi = Environment.MachineName,
            elapsedMs = sw.ElapsedMilliseconds,
            error = "Da thu toi da 4 lan nhung khong goi duoc Backend",
            detail = ex.Message
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/jobs", async (
    HttpRequest httpRequest,
    IHttpClientFactory httpFactory,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    CreateJobRequest? payload = null;
    if (httpRequest.ContentLength > 0)
    {
        try
        {
            payload = await httpRequest.ReadFromJsonAsync<CreateJobRequest>(cancellationToken: ct);
        }
        catch
        {
            return Results.BadRequest(new { student = StudentInfo.Mssv, error = "JSON khong hop le" });
        }
    }

    var jobId = StudentInfo.JobIdBase + Interlocked.Increment(ref jobSeq);
    var idempotencyKey = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
    var title = string.IsNullOrWhiteSpace(payload?.Title) ? $"Bai nop {jobId}" : payload.Title;

    var sw = Stopwatch.StartNew();
    try
    {
        var client = httpFactory.CreateClient("Backend");
        var bodyJson = JsonSerializer.Serialize(new
        {
            jobId,
            student = StudentInfo.Mssv,
            title
        });

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
        {
            Content = new StringContent(bodyJson, Encoding.UTF8, "application/json")
        };

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            req.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        using var response = await client.SendAsync(req, ct);
        sw.Stop();

        logger.LogInformation(
            "{Tag} POST /api/jobs job={JobId} -> Backend {Status} sau {ElapsedMs} ms",
            StudentInfo.Tag, jobId, (int)response.StatusCode, sw.ElapsedMilliseconds);

        if (!response.IsSuccessStatusCode)
        {
            return Results.Json(new
            {
                student = StudentInfo.Mssv,
                jobId,
                idempotencyKey = idempotencyKey ?? "(khong co)",
                elapsedMs = sw.ElapsedMilliseconds,
                error = $"Backend tra {(int)response.StatusCode} sau cac lan thu lai"
            }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var backendJson = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            jobId,
            idempotencyKey = idempotencyKey ?? "(khong co)",
            elapsedMs = sw.ElapsedMilliseconds,
            backend = backendJson
        }, statusCode: StatusCodes.Status201Created);
    }
    catch (Exception ex)
    {
        sw.Stop();
        logger.LogError(
            "{Tag} POST /api/jobs job={JobId} THAT BAI sau {ElapsedMs} ms: {Error}",
            StudentInfo.Tag, jobId, sw.ElapsedMilliseconds, ex.Message);

        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            jobId,
            elapsedMs = sw.ElapsedMilliseconds,
            error = "Khong gui duoc job sang Backend",
            detail = ex.Message
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

await app.RunAsync();
return 0;

public sealed record CreateJobRequest(string? Title);

public sealed class BackendReachableCheck(IHttpClientFactory httpFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var client = httpFactory.CreateClient("BackendHealth");
            using var resp = await client.GetAsync("/health", cancellationToken);
            return resp.IsSuccessStatusCode
                ? HealthCheckResult.Healthy("Backend san sang")
                : HealthCheckResult.Unhealthy($"Backend tra {(int)resp.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"Khong ket noi duoc Backend: {ex.Message}");
        }
    }
}
