using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http.Resilience;
using OpsDemo.Shared;
using Polly;

if (args.Contains("--health", StringComparer.OrdinalIgnoreCase))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("DEMO_");
builder.Configuration.AddCommandLine(args);
var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = builder.Configuration["RunMode"] ?? "(khong co)";
var retryLogger = LoggerFactory.Create(logging => logging.AddConsole()).CreateLogger("BackendRetry");

builder.Services.AddHealthChecks().AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);
builder.Services.AddHttpClient("BackendNoRetry", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    client.Timeout = TimeSpan.FromSeconds(2);
});
builder.Services.AddHttpClient("Backend", client => client.BaseAddress = new Uri(backendUrl))
    .AddStandardResilienceHandler(options =>
    {
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(20);
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
        options.Retry.MaxRetryAttempts = 3;
        options.Retry.Delay = TimeSpan.FromSeconds(1);
        options.Retry.BackoffType = DelayBackoffType.Exponential;
        options.Retry.UseJitter = true;
        options.Retry.OnRetry = retry =>
        {
            var reason = retry.Outcome.Exception?.GetType().Name
                ?? retry.Outcome.Result?.StatusCode.ToString()
                ?? "unknown";
            retryLogger.LogWarning("Thu lai lan {Attempt}: Ly do {Reason}", retry.AttemptNumber + 1, reason);
            return ValueTask.CompletedTask;
        };
    });

var app = builder.Build();
app.Logger.LogInformation("{Tag} WebApi khoi dong. RunMode={RunMode}, BackendUrl={BackendUrl}, May={Machine}",
    StudentInfo.Tag, runMode, backendUrl, Environment.MachineName);
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapGet("/", () => $"WebApi (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapGet("/api/config", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    runMode,
    backendUrl,
    machine = Environment.MachineName
}));

app.MapGet("/api/status", async (IHttpClientFactory factory, CancellationToken ct) =>
{
    var http = factory.CreateClient("Backend");
    var stopwatch = Stopwatch.StartNew();
    try
    {
        using var response = await http.GetAsync("/api/work", ct);
        response.EnsureSuccessStatusCode();
        var backend = await response.Content.ReadFromJsonAsync<BackendWork>(ct);
        app.Logger.LogInformation("{Tag} /api/status OK sau {ElapsedMs} ms", StudentInfo.Tag, stopwatch.ElapsedMilliseconds);
        return Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName,
            elapsedMs = stopwatch.ElapsedMilliseconds, backend });
    }
    catch (Exception ex) when (IsBackendFailure(ex))
    {
        app.Logger.LogError("{Tag} /api/status THAT BAI sau {ElapsedMs} ms: {Error}", StudentInfo.Tag,
            stopwatch.ElapsedMilliseconds, ex.GetType().Name);
        return Results.Problem(title: "Backend khong tra loi",
            detail: $"Da thu toi da 4 lan trong {stopwatch.ElapsedMilliseconds} ms. Loi cuoi: {ex.GetType().Name}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

var nextJobId = StudentInfo.IdBase;
app.MapPost("/api/jobs", async (CreateJobRequest request, HttpRequest httpRequest,
    IHttpClientFactory factory, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Title))
        return Results.BadRequest(new { error = "title khong duoc de trong" });

    var jobId = Interlocked.Increment(ref nextJobId);
    var key = httpRequest.Headers["Idempotency-Key"].ToString();
    using var message = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
    {
        Content = JsonContent.Create(new BackendTask(jobId, request.Title.Trim()))
    };
    if (!string.IsNullOrWhiteSpace(key))
        message.Headers.TryAddWithoutValidation("Idempotency-Key", key);

    var stopwatch = Stopwatch.StartNew();
    try
    {
        using var response = await factory.CreateClient("Backend").SendAsync(message, ct);
        var body = await response.Content.ReadFromJsonAsync<BackendTaskResult>(ct);
        app.Logger.LogInformation("{Tag} POST /api/jobs job={JobId} key={Key} -> Backend {Status} sau {ElapsedMs} ms",
            StudentInfo.Tag, jobId, string.IsNullOrEmpty(key) ? "(khong co)" : key,
            (int)response.StatusCode, stopwatch.ElapsedMilliseconds);
        return Results.Json(new { student = StudentInfo.Mssv, jobId, idempotencyKey = key,
            elapsedMs = stopwatch.ElapsedMilliseconds, backend = body }, statusCode: (int)response.StatusCode);
    }
    catch (Exception ex) when (IsBackendFailure(ex))
    {
        app.Logger.LogError("{Tag} POST /api/jobs job={JobId} THAT BAI: {Error}", StudentInfo.Tag, jobId, ex.GetType().Name);
        return Results.Problem(title: "Backend khong tra loi", detail: ex.GetType().Name,
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();
return 0;

static bool IsBackendFailure(Exception exception) =>
    exception is HttpRequestException or TimeoutException or TaskCanceledException or Polly.Timeout.TimeoutRejectedException;

public sealed record CreateJobRequest(string Title);
public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record BackendWork(string Student, string Backend, int ProcessId, long Calls, int TasksReceived, int TasksProcessed);

public sealed class BackendReachableCheck(IHttpClientFactory factory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await factory.CreateClient("BackendNoRetry").GetAsync("/health", cancellationToken);
            return response.StatusCode == HttpStatusCode.OK
                ? HealthCheckResult.Healthy("Backend tra loi 200")
                : HealthCheckResult.Unhealthy($"Backend tra {(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"Khong goi duoc Backend: {ex.GetType().Name}");
        }
    }
}
