using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpsDemo.Shared;
using Polly;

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

ILogger? retryLogger = null;

builder.Services.AddHttpClient("Backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    // KHONG dat client.Timeout = 5s (se cat ngang chuoi retry!)
})
.AddStandardResilienceHandler(options =>
{
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
    options.Retry.MaxRetryAttempts = 3;
    options.Retry.BackoffType = DelayBackoffType.Exponential;
    options.Retry.Delay = TimeSpan.FromSeconds(1); // ~1, 2, 4 s
    options.Retry.UseJitter = true;
    options.Retry.OnRetry = args =>
    {
        var reason = args.Outcome.Result is { } res
            ? $"HTTP {(int)res.StatusCode}"
            : args.Outcome.Exception?.GetType().Name ?? "Unknown";

        retryLogger?.LogWarning(
            "{Tag} Thu lai lan {Attempt} sau {DelayMs} ms. Ly do: {Reason}",
            StudentInfo.Tag,
            args.AttemptNumber + 1,
            (int)args.RetryDelay.TotalMilliseconds,
            reason);
        return ValueTask.CompletedTask;
    };
});

// Client rieng cho readiness check (timeout 2s, khong retry)
builder.Services.AddHttpClient("HealthCheck", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    client.Timeout = TimeSpan.FromSeconds(2);
});

// Health check hai muc: liveness (/health) va readiness (/health/ready)
builder.Services.AddHealthChecks()
    .AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);

builder.Services.AddSingleton<JobIdCounter>();

var app = builder.Build();
retryLogger = app.Logger;

// Liveness: chi kiem tra tien trinh WebApi con song
app.MapHealthChecks("/health", new() { Predicate = _ => false });

// Readiness: kiem tra cac muc co tag "ready" (goi Backend /health)
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });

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

        logger.LogInformation(
            "{Tag} GET /api/status -> Backend {Status} sau {ElapsedMs} ms (PID={PID})",
            StudentInfo.Tag, (int)response.StatusCode, sw.ElapsedMilliseconds, Environment.ProcessId);

        if (!response.IsSuccessStatusCode)
        {
            return Results.Json(new
            {
                student = StudentInfo.Mssv,
                webapi = Environment.MachineName,
                processId = Environment.ProcessId,
                elapsedMs = sw.ElapsedMilliseconds,
                error = $"Backend tra ma {(int)response.StatusCode} (da thu toi da 4 lan)",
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
        logger.LogWarning(ex,
            "{Tag} GET /api/status THAT BAI sau {ElapsedMs} ms (PID={PID})",
            StudentInfo.Tag, sw.ElapsedMilliseconds, Environment.ProcessId);
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            webapi = Environment.MachineName,
            processId = Environment.ProcessId,
            elapsedMs = sw.ElapsedMilliseconds,
            error = "Khong ket noi duoc BackendWorker (da thu toi da 4 lan)",
            detail = ex.Message
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

// POST /api/jobs: sinh ma job theo MSSV (<4 so cuoi>01, 02...), chuyen tiep Idempotency-Key neu co
app.MapPost("/api/jobs", async (
    CreateJobRequest request,
    HttpRequest httpRequest,
    JobIdCounter counter,
    IHttpClientFactory factory,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    var jobId = counter.Next();
    var idempotencyKey = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
    var payloadJson = JsonSerializer.Serialize(new { jobId, title = request.Title });

    var sw = Stopwatch.StartNew();
    var client = factory.CreateClient("Backend");

    try
    {
        using var reqMsg = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
        {
            Content = new StringContent(payloadJson, Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            reqMsg.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        var response = await client.SendAsync(reqMsg, ct);
        sw.Stop();
        var body = await response.Content.ReadAsStringAsync(ct);

        logger.LogInformation(
            "{Tag} POST /api/jobs job={JobId} key={Key} -> Backend {Status} sau {ElapsedMs} ms (PID={PID})",
            StudentInfo.Tag,
            jobId,
            string.IsNullOrWhiteSpace(idempotencyKey) ? "(khong co)" : idempotencyKey,
            (int)response.StatusCode,
            sw.ElapsedMilliseconds,
            Environment.ProcessId);

        if (!response.IsSuccessStatusCode)
        {
            return Results.Json(new
            {
                student = StudentInfo.Mssv,
                jobId,
                idempotencyKey,
                elapsedMs = sw.ElapsedMilliseconds,
                error = $"Backend tra ma {(int)response.StatusCode}",
                detail = body
            }, statusCode: (int)response.StatusCode);
        }

        using var doc = JsonDocument.Parse(body);
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            jobId,
            idempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey,
            elapsedMs = sw.ElapsedMilliseconds,
            backend = doc.RootElement.Clone()
        }, statusCode: StatusCodes.Status201Created);
    }
    catch (Exception ex)
    {
        sw.Stop();
        logger.LogWarning(ex,
            "{Tag} POST /api/jobs job={JobId} THAT BAI sau {ElapsedMs} ms (PID={PID})",
            StudentInfo.Tag, jobId, sw.ElapsedMilliseconds, Environment.ProcessId);
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            jobId,
            elapsedMs = sw.ElapsedMilliseconds,
            error = "Khong gui duoc job toi BackendWorker",
            detail = ex.Message
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Logger.LogInformation("{Tag} WebApi khoi dong. PID={PID}, BackendUrl={BackendUrl}",
    StudentInfo.Tag, Environment.ProcessId, backendUrl);

app.Run();
return 0;

public sealed record CreateJobRequest(string Title);

public sealed class JobIdCounter
{
    private int _current = StudentInfo.JobIdBase; // MSSV ...0120 -> 12001, 12002...
    public int Next() => Interlocked.Increment(ref _current);
}

public sealed class BackendReachableCheck(IHttpClientFactory factory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var client = factory.CreateClient("HealthCheck");
            var res = await client.GetAsync("/health", cancellationToken);
            return res.IsSuccessStatusCode
                ? HealthCheckResult.Healthy($"{StudentInfo.Tag} Backend san sang")
                : HealthCheckResult.Unhealthy($"{StudentInfo.Tag} Backend tra ma {(int)res.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"{StudentInfo.Tag} Khong ket noi duoc Backend", ex);
        }
    }
}
