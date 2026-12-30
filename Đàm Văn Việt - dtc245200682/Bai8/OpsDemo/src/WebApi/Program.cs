using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Polly;

if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("DEMO_");
builder.Configuration.AddCommandLine(args);
var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = builder.Configuration["RunMode"] ?? "unknown";
builder.Services.AddHealthChecks().AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);
ILogger? retryLogger = null;
builder.Services.AddHttpClient("Backend", c =>
{
    c.BaseAddress = new Uri(backendUrl);
    c.Timeout = Timeout.InfiniteTimeSpan; // TotalRequestTimeout owns the total budget.
}).AddStandardResilienceHandler(o =>
{
    o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
    o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
    o.Retry.MaxRetryAttempts = 3;
    o.Retry.BackoffType = DelayBackoffType.Exponential;
    o.Retry.Delay = TimeSpan.FromSeconds(1);
    o.Retry.UseJitter = true;
    // POST retries are intentional for the PT1 teaching experiment.
    o.Retry.OnRetry = a =>
    {
        retryLogger?.LogWarning("{Tag} Thu lai lan {Attempt} sau {DelayMs} ms. Ly do: {Reason}",
            StudentInfo.Tag, a.AttemptNumber + 1, (int)a.RetryDelay.TotalMilliseconds,
            a.Outcome.Exception?.GetType().Name ?? $"HTTP {(int)a.Outcome.Result!.StatusCode}");
        return ValueTask.CompletedTask;
    };
});
builder.Services.AddHttpClient("BackendNoRetry", c =>
{
    c.BaseAddress = new Uri(backendUrl);
    c.Timeout = TimeSpan.FromSeconds(2);
});
var app = builder.Build();
retryLogger = app.Logger;
app.Logger.LogInformation("{Tag} WebApi khoi dong RunMode={RunMode}, BackendUrl={BackendUrl}, May={Machine}",
    StudentInfo.Tag, runMode, backendUrl, Environment.MachineName);
app.MapHealthChecks("/health", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });
app.MapGet("/", () => Results.Ok(new { student = StudentInfo.Mssv, service = "WebApi", machine = Environment.MachineName }));
app.MapGet("/api/config", () => Results.Ok(new { student = StudentInfo.Mssv, runMode, backendUrl, machine = Environment.MachineName }));
app.MapGet("/api/status", async (IHttpClientFactory factory, CancellationToken ct) =>
{
    var sw = Stopwatch.StartNew();
    try
    {
        var backend = await factory.CreateClient("Backend").GetFromJsonAsync<BackendWork>("/api/work", ct);
        return Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName, elapsedMs = sw.ElapsedMilliseconds, backend });
    }
    catch (Exception ex) when (IsBackendFailure(ex))
    {
        return Results.Problem(title: "Backend khong tra loi", detail: $"Da thu toi da 4 lan trong {sw.ElapsedMilliseconds} ms. Loi: {ex.GetType().Name}", statusCode: 503);
    }
});
var nextJobId = StudentInfo.IdBase;
app.MapPost("/api/jobs", async (CreateJobRequest request, HttpRequest incoming, IHttpClientFactory factory, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Title)) return Results.BadRequest(new { student = StudentInfo.Mssv, error = "Title bat buoc" });
    var jobId = Interlocked.Increment(ref nextJobId);
    var key = incoming.Headers["Idempotency-Key"].ToString();
    using var message = new HttpRequestMessage(HttpMethod.Post, "/api/tasks") { Content = JsonContent.Create(new BackendTask(jobId, request.Title)) };
    if (!string.IsNullOrWhiteSpace(key)) message.Headers.Add("Idempotency-Key", key);
    var sw = Stopwatch.StartNew();
    try
    {
        using var response = await factory.CreateClient("Backend").SendAsync(message, ct);
        // Do not parse a 5xx empty body as JSON: retry exhaustion must return 503.
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<BackendTaskResult>(ct);
        return Results.Json(new { student = StudentInfo.Mssv, jobId, idempotencyKey = key, elapsedMs = sw.ElapsedMilliseconds, backend = body }, statusCode: (int)response.StatusCode);
    }
    catch (Exception ex) when (IsBackendFailure(ex))
    {
        return Results.Problem(title: "Backend khong tra loi", detail: $"{ex.GetType().Name} sau {sw.ElapsedMilliseconds} ms", statusCode: 503);
    }
});
app.Run();
return 0;

static bool IsBackendFailure(Exception ex) => ex is HttpRequestException or OperationCanceledException or TimeoutException or Polly.Timeout.TimeoutRejectedException or Polly.CircuitBreaker.BrokenCircuitException;
public sealed record CreateJobRequest(string Title);
public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record BackendWork(string Student, string Backend, int ProcessId, long Calls, int TasksReceived, int TasksProcessed);
public sealed class BackendReachableCheck(IHttpClientFactory factory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            using var r = await factory.CreateClient("BackendNoRetry").GetAsync("/health", ct);
            return r.StatusCode == HttpStatusCode.OK ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy($"HTTP {(int)r.StatusCode}");
        }
        catch (Exception ex) { return HealthCheckResult.Unhealthy(ex.GetType().Name); }
    }
}
