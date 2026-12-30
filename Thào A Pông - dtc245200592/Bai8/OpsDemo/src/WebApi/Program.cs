using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpsDemo.Shared;
using Polly;

// Vung 0: Tu kham thay cho curl trong Docker HEALTHCHECK
if (args.Contains("--health"))
{
    var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080";
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var r = await probe.GetAsync($"http://localhost:{port}/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

// Vung 1: Cau hinh phan lop - nguon nap SAU thang nguon nap TRUOC
// bien moi truong DEMO_RunMode -> khoa RunMode
builder.Configuration.AddEnvironmentVariables("DEMO_");
// nguon them SAU thang -> nap lai dong lenh
builder.Configuration.AddCommandLine(args);

var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = builder.Configuration["RunMode"] ?? "appsettings.json";

// Vung 2: Health check hai muc (/health va /health/ready)
builder.Services.AddHttpClient("BackendHealth", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    client.Timeout = TimeSpan.FromSeconds(2);
});
builder.Services.AddHealthChecks()
    .AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);

// Vung 3: Timeout + Retry bang AddStandardResilienceHandler (KHONG dat client.Timeout = 5s)
builder.Services.AddHttpClient("Backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    client.Timeout = Timeout.InfiniteTimeSpan;
})
.AddStandardResilienceHandler(options =>
{
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
    options.CircuitBreaker.MinimumThroughput = 100;
    options.Retry.MaxRetryAttempts = 3;
    options.Retry.BackoffType = DelayBackoffType.Exponential;
    options.Retry.Delay = TimeSpan.FromSeconds(1); // ~1, 2, 4 s
    options.Retry.UseJitter = true;
    options.Retry.ShouldHandle = args =>
    {
        if (args.Outcome.Result is HttpResponseMessage resp)
        {
            var code = (int)resp.StatusCode;
            return ValueTask.FromResult(code >= 500 || code == 408 || code == 429);
        }
        return ValueTask.FromResult(args.Outcome.Exception is HttpRequestException
            or Polly.Timeout.TimeoutRejectedException
            or TaskCanceledException);
    };
    options.Retry.OnRetry = args =>
    {
        var reason = args.Outcome.Result is HttpResponseMessage resp
            ? $"HTTP {(int)resp.StatusCode}"
            : args.Outcome.Exception?.GetType().Name ?? "Unknown";
        var delayMs = (int)args.RetryDelay.TotalMilliseconds;
        Console.WriteLine(
            $"warn: WebApi.Retry[0]\n      {StudentInfo.Tag} Thu lai lan {args.AttemptNumber + 1} sau {delayMs} ms. Ly do: {reason}");
        return ValueTask.CompletedTask;
    };
});

var app = builder.Build();
var logger = app.Logger;
int jobSeq = 0;

// Chi kiem tra tien trinh con song
app.MapHealthChecks("/health", new() { Predicate = _ => false });
// Kiem tra cac muc co tag "ready" (goi Backend /health)
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });

app.MapGet("/", () => Results.Ok(new
{
    service = "WebApi",
    student = StudentInfo.Mssv,
    runMode,
    machine = Environment.MachineName
}));

app.MapGet("/api/config", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    runMode,
    backendUrl,
    machine = Environment.MachineName
}));

app.MapGet("/api/status", async (IHttpClientFactory httpFactory) =>
{
    var client = httpFactory.CreateClient("Backend");
    var sw = Stopwatch.StartNew();
    try
    {
        using var response = await client.GetAsync("/api/work");
        sw.Stop();
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("{Tag} GET /api/status THAT BAI sau {ElapsedMs} ms (HTTP {Status})",
                StudentInfo.Tag, sw.ElapsedMilliseconds, (int)response.StatusCode);
            return Results.Json(new
            {
                student = StudentInfo.Mssv,
                webapi = runMode,
                elapsedMs = sw.ElapsedMilliseconds,
                error = "Da thu toi da 4 lan",
                statusCode = (int)response.StatusCode
            }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        using var doc = JsonDocument.Parse(body);
        logger.LogInformation("{Tag} GET /api/status -> Backend {Status} sau {ElapsedMs} ms",
            StudentInfo.Tag, (int)response.StatusCode, sw.ElapsedMilliseconds);

        return Results.Ok(new
        {
            student = StudentInfo.Mssv,
            webapi = runMode,
            elapsedMs = sw.ElapsedMilliseconds,
            backend = doc.RootElement.Clone()
        });
    }
    catch (Exception ex)
    {
        sw.Stop();
        logger.LogError("{Tag} GET /api/status THAT BAI sau {ElapsedMs} ms: {Error}",
            StudentInfo.Tag, sw.ElapsedMilliseconds, ex.Message);
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            webapi = runMode,
            elapsedMs = sw.ElapsedMilliseconds,
            error = "Da thu toi da 4 lan",
            detail = ex.Message
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/jobs", async (CreateJobRequest req, HttpRequest httpReq, IHttpClientFactory httpFactory) =>
{
    var jobId = req.JobId ?? StudentInfo.MakeJobId(Interlocked.Increment(ref jobSeq));
    var idempotencyKey = httpReq.Headers["Idempotency-Key"].FirstOrDefault()?.Trim();
    var client = httpFactory.CreateClient("Backend");
    var sw = Stopwatch.StartNew();

    try
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
        {
            Content = JsonContent.Create(new { jobId, title = req.Title })
        };
        if (!string.IsNullOrEmpty(idempotencyKey))
            message.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);

        using var response = await client.SendAsync(message);
        sw.Stop();
        var body = await response.Content.ReadAsStringAsync();

        logger.LogInformation("{Tag} POST /api/jobs job={JobId} -> Backend {Status} sau {ElapsedMs} ms",
            StudentInfo.Tag, jobId, (int)response.StatusCode, sw.ElapsedMilliseconds);

        if (!string.IsNullOrWhiteSpace(body))
        {
            using var doc = JsonDocument.Parse(body);
            return Results.Json(new
            {
                student = StudentInfo.Mssv,
                jobId,
                elapsedMs = sw.ElapsedMilliseconds,
                backend = doc.RootElement.Clone()
            }, statusCode: (int)response.StatusCode);
        }

        return Results.StatusCode((int)response.StatusCode);
    }
    catch (Exception ex)
    {
        sw.Stop();
        logger.LogError("{Tag} POST /api/jobs job={JobId} THAT BAI sau {ElapsedMs} ms: {Error}",
            StudentInfo.Tag, jobId, sw.ElapsedMilliseconds, ex.Message);
        return Results.Json(new
        {
            student = StudentInfo.Mssv,
            jobId,
            elapsedMs = sw.ElapsedMilliseconds,
            error = ex.Message
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();
return 0;

public sealed record CreateJobRequest(string Title, int? JobId = null);

public sealed class BackendReachableCheck(IHttpClientFactory httpFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var client = httpFactory.CreateClient("BackendHealth");
            using var response = await client.GetAsync("/health", cancellationToken);
            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy("Backend reachable")
                : HealthCheckResult.Unhealthy($"Backend returned {(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Backend unreachable", ex);
        }
    }
}
