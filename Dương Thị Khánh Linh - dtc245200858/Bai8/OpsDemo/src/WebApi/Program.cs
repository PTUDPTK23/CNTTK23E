using System.Diagnostics;
using OpsDemo.Shared;
using Polly;
using Polly.Retry;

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
var appLogger = LoggerFactory.Create(b => b.AddConsole()).CreateLogger("Retry");
builder.Services.AddHttpClient("Backend", client => client.BaseAddress = new Uri(backendUrl))
    .AddStandardResilienceHandler(options =>
    {
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
        options.Retry.MaxRetryAttempts = 3;
        options.Retry.BackoffType = DelayBackoffType.Exponential;
        options.Retry.Delay = TimeSpan.FromSeconds(1);
        options.Retry.UseJitter = true;
        options.Retry.OnRetry = a =>
        {
            var reason = a.Outcome.Exception?.GetType().Name ?? $"HTTP {(int?)a.Outcome.Result?.StatusCode}";
            appLogger.LogWarning("{Tag} Thu lai lan {Attempt} sau {DelayMs} ms. Ly do: {Reason}", StudentInfo.Tag, a.AttemptNumber + 1, (int)a.RetryDelay.TotalMilliseconds, reason);
            return ValueTask.CompletedTask;
        };
    });
builder.Services.AddHealthChecks().AddCheck<BackendCheck>("backend", tags: ["ready"]);
var app = builder.Build();
app.MapHealthChecks("/health", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });
app.MapGet("/api/config", (IConfiguration c) => Results.Ok(new { student = StudentInfo.Mssv, runMode = c["RunMode"], backendUrl = c["BackendUrl"], machine = Environment.MachineName }));
app.MapGet("/api/status", async (IHttpClientFactory factory, CancellationToken ct) =>
{
    var sw = Stopwatch.StartNew();
    try
    {
        var response = await factory.CreateClient("Backend").GetFromJsonAsync<object>("/api/work", ct);
        return Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName, elapsedMs = sw.ElapsedMilliseconds, backend = response });
    }
    catch (Exception ex) { return Results.Json(new { student = StudentInfo.Mssv, error = ex.Message, elapsedMs = sw.ElapsedMilliseconds }, statusCode: 503); }
});
app.MapPost("/api/jobs", async (HttpRequest request, IHttpClientFactory factory, CancellationToken ct) =>
{
    var body = await request.ReadFromJsonAsync<JobRequest>(cancellationToken: ct) ?? new("085801");
    var key = request.Headers["Idempotency-Key"].FirstOrDefault();
    using var taskRequest = new HttpRequestMessage(HttpMethod.Post, "/api/tasks") { Content = JsonContent.Create(new { jobId = body.JobId }) };
    if (!string.IsNullOrWhiteSpace(key)) taskRequest.Headers.TryAddWithoutValidation("Idempotency-Key", key);
    var result = await factory.CreateClient("Backend").SendAsync(taskRequest, ct);
    var content = await result.Content.ReadFromJsonAsync<object>(cancellationToken: ct);
    return Results.Json(new { student = StudentInfo.Mssv, jobId = body.JobId, idempotencyKey = key, backend = content }, statusCode: (int)result.StatusCode);
});
app.Run();
return 0;

record JobRequest(string JobId);
sealed class BackendCheck(IHttpClientFactory factory) : Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck
{
    public async Task<Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult> CheckHealthAsync(Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckContext context, CancellationToken ct = default)
    {
        try { var r = await factory.CreateClient("Backend").GetAsync("/health", ct); return r.IsSuccessStatusCode ? Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy() : Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Unhealthy("Backend unavailable"); }
        catch (Exception e) { return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Unhealthy("Backend unavailable", e); }
    }
}
