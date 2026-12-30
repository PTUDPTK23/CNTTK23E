using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpsDemo.Shared;
using Polly;

// Vung 0: tu kham thay cho curl trong HEALTHCHECK
if (args.Contains("--health"))
{
    var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080";
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        var r = await probe.GetAsync($"http://localhost:{port}/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

// Vung 1: cau hinh phan lop - nguon nap SAU thang nguon nap TRUOC
// Thu tu: appsettings.json < appsettings.{Env}.json < bien moi truong DEMO_* < dong lenh --Key=Value
builder.Configuration.AddEnvironmentVariables("DEMO_");
builder.Configuration.AddCommandLine(args);

var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";

// Vung 2: health check 2 muc
builder.Services.AddHttpClient("BackendProbe", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    client.Timeout = TimeSpan.FromSeconds(2);
});

builder.Services.AddHealthChecks()
    .AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);

// Vung 3: HttpClient + timeout/retry bang AddStandardResilienceHandler (Ma nguon 8.10, da chinh)
ILogger? retryLogger = null;
builder.Services.AddHttpClient("Backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    // KHONG dat client.Timeout = 5s (cat ngang retry)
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
        var reason = args.Outcome.Result is not null
            ? $"HTTP {(int)args.Outcome.Result.StatusCode}"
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

builder.Services.AddSingleton<JobIdSequence>();

var app = builder.Build();
retryLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Retry");

// Chi kiem tra tien trinh con song
app.MapHealthChecks("/health", new() { Predicate = _ => false });

// Kiem tra phu thuoc co tag "ready" (goi Backend /health)
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });

app.MapGet("/", () => Results.Ok(new
{
    service = "WebApi",
    student = StudentInfo.Mssv,
    processId = Environment.ProcessId,
    machine = Environment.MachineName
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
    var client = httpFactory.CreateClient("Backend");
    var sw = Stopwatch.StartNew();
    try
    {
        using var response = await client.GetAsync("/api/work", ct);
        sw.Stop();

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("{Tag} /api/status THAT BAI: HTTP {Status} sau {ElapsedMs} ms",
                StudentInfo.Tag, (int)response.StatusCode, sw.ElapsedMilliseconds);
            return Results.Json(new
            {
                student = StudentInfo.Mssv,
                error = "Da thu toi da 4 lan",
                statusCode = (int)response.StatusCode,
                elapsedMs = sw.ElapsedMilliseconds
            }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var backendJson = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        var mode = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true"
            ? "container"
            : "vm";

        logger.LogInformation("{Tag} GET /api/status -> Backend {Status} sau {ElapsedMs} ms",
            StudentInfo.Tag, (int)response.StatusCode, sw.ElapsedMilliseconds);

        return Results.Ok(new
        {
            student = StudentInfo.Mssv,
            webapi = mode,
            elapsedMs = sw.ElapsedMilliseconds,
            backend = backendJson
        });
    }
    catch (Exception ex)
    {
        sw.Stop();
        logger.LogError(ex, "{Tag} /api/status THAT BAI sau {ElapsedMs} ms",
            StudentInfo.Tag, sw.ElapsedMilliseconds);
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            error = "Da thu toi da 4 lan",
            reason = ex.GetType().Name,
            elapsedMs = sw.ElapsedMilliseconds
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/jobs", async (
    CreateJobRequest req,
    HttpRequest httpRequest,
    JobIdSequence seq,
    IHttpClientFactory httpFactory,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    var jobId = seq.Next();
    var idempotencyKey = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
    var client = httpFactory.CreateClient("Backend");
    var sw = Stopwatch.StartNew();

    try
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
        {
            Content = JsonContent.Create(new { jobId, title = req.Title })
        };
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            message.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        using var response = await client.SendAsync(message, ct);
        sw.Stop();

        logger.LogInformation(
            "{Tag} POST /api/jobs job={JobId} -> Backend {Status} sau {ElapsedMs} ms",
            StudentInfo.Tag, jobId, (int)response.StatusCode, sw.ElapsedMilliseconds);

        var bodyText = await response.Content.ReadAsStringAsync(ct);
        JsonElement? parsed = null;
        try { parsed = JsonSerializer.Deserialize<JsonElement>(bodyText); } catch { }

        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            jobId,
            idempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey,
            elapsedMs = sw.ElapsedMilliseconds,
            backendStatus = (int)response.StatusCode,
            result = parsed
        }, statusCode: (int)response.StatusCode);
    }
    catch (Exception ex)
    {
        sw.Stop();
        logger.LogError(ex, "{Tag} POST /api/jobs job={JobId} THAT BAI sau {ElapsedMs} ms",
            StudentInfo.Tag, jobId, sw.ElapsedMilliseconds);
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            jobId,
            error = ex.GetType().Name,
            elapsedMs = sw.ElapsedMilliseconds
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();
return 0;

public sealed record CreateJobRequest(string Title);

public sealed class JobIdSequence
{
    private int _next = StudentInfo.JobIdBase;
    public int Next() => Interlocked.Increment(ref _next);
}

public sealed class BackendReachableCheck(IHttpClientFactory httpFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var client = httpFactory.CreateClient("BackendProbe");
            using var res = await client.GetAsync("/health", cancellationToken);
            return res.IsSuccessStatusCode
                ? HealthCheckResult.Healthy("Backend reachable")
                : HealthCheckResult.Unhealthy($"Backend returned {(int)res.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"Backend unreachable: {ex.Message}");
        }
    }
}
