using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.Timeout;
using Polly.CircuitBreaker;

if (args.Contains("--health"))
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using var response = await client.GetAsync("http://localhost:8080/health");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
// Nạp lại dòng lệnh để nó có ưu tiên cao hơn các biến DEMO_.
builder.Configuration.AddEnvironmentVariables("DEMO_").AddCommandLine(args);
var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = builder.Configuration["RunMode"] ?? "appsettings.json";

builder.Services.AddHealthChecks()
    .AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);

ILogger? retryLogger = null;
builder.Services.AddHttpClient("Backend", client => client.BaseAddress = new Uri(backendUrl))
    .AddStandardResilienceHandler(options =>
    {
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
        options.Retry.MaxRetryAttempts = 3;
        options.Retry.BackoffType = DelayBackoffType.Exponential;
        options.Retry.Delay = TimeSpan.FromSeconds(1);
        options.Retry.UseJitter = true;
        options.Retry.OnRetry = attempt =>
        {
            var reason = attempt.Outcome.Exception?.GetType().Name
                ?? $"HTTP {(int)attempt.Outcome.Result!.StatusCode}";
            retryLogger?.LogWarning("{Tag} Thu lai lan {Attempt} sau {DelayMs} ms. Ly do: {Reason}",
                StudentInfo.Tag, attempt.AttemptNumber + 1,
                (int)attempt.RetryDelay.TotalMilliseconds, reason);
            return ValueTask.CompletedTask;
        };
    });

builder.Services.AddHttpClient("BackendNoRetry", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    client.Timeout = TimeSpan.FromSeconds(2);
});

var app = builder.Build();
retryLogger = app.Logger;
app.Logger.LogInformation("{Tag} WebApi khoi dong. RunMode={RunMode}, BackendUrl={BackendUrl}, May={Machine}",
    StudentInfo.Tag, runMode, backendUrl, Environment.MachineName);

app.MapHealthChecks("/health", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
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
    var timer = Stopwatch.StartNew();
    try
    {
        var backend = await http.GetFromJsonAsync<BackendWork>("/api/work", ct);
        app.Logger.LogInformation("{Tag} /api/status OK sau {ElapsedMs} ms",
            StudentInfo.Tag, timer.ElapsedMilliseconds);
        return Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName,
            elapsedMs = timer.ElapsedMilliseconds, backend });
    }
    catch (Exception ex) when (ex is HttpRequestException or TimeoutRejectedException or BrokenCircuitException)
    {
        app.Logger.LogWarning("{Tag} /api/status THAT BAI sau {ElapsedMs} ms: {Error}",
            StudentInfo.Tag, timer.ElapsedMilliseconds, ex.GetType().Name);
        return Results.Problem(title: "Backend khong tra loi",
            detail: $"Da thu toi da 4 lan trong {timer.ElapsedMilliseconds} ms. Loi cuoi: {ex.GetType().Name}",
            statusCode: 503);
    }
});

var nextJobId = StudentInfo.IdBase;
app.MapPost("/api/jobs", async (CreateJobRequest request, HttpRequest incoming,
    IHttpClientFactory factory, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Title))
        return Results.BadRequest(new { student = StudentInfo.Mssv, error = "Can nhap title." });

    var jobId = Interlocked.Increment(ref nextJobId);
    var key = incoming.Headers["Idempotency-Key"].ToString().Trim();
    // Cùng một HTTP message (cùng jobId và key) được dùng trong các lần retry.
    using var message = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
    {
        Content = JsonContent.Create(new BackendTask(jobId, request.Title))
    };
    if (key.Length > 0)
        message.Headers.Add("Idempotency-Key", key);

    var timer = Stopwatch.StartNew();
    try
    {
        var http = factory.CreateClient("Backend");
        using var response = await http.SendAsync(message, ct);
        app.Logger.LogInformation("{Tag} POST /api/jobs job={JobId} key={Key} -> Backend {Status} sau {ElapsedMs} ms",
            StudentInfo.Tag, jobId, key, (int)response.StatusCode, timer.ElapsedMilliseconds);
        if (!response.IsSuccessStatusCode)
            return Results.Problem(title: "Backend tra loi loi", statusCode: (int)response.StatusCode);

        var backend = await response.Content.ReadFromJsonAsync<BackendTaskResult>(ct);
        if (backend is null)
            return Results.Problem(title: "Phan hoi Backend thieu du lieu", statusCode: 502);

        return Results.Json(new { student = StudentInfo.Mssv, jobId = backend.JobId,
            idempotencyKey = key, elapsedMs = timer.ElapsedMilliseconds, backend },
            statusCode: (int)response.StatusCode);
    }
    catch (JsonException)
    {
        return Results.Problem(title: "Phan hoi Backend khong hop le", statusCode: 502);
    }
    catch (Exception ex) when (ex is HttpRequestException or TimeoutRejectedException or BrokenCircuitException)
    {
        return Results.Problem(title: "Backend khong tra loi", detail: ex.GetType().Name, statusCode: 503);
    }
});

app.Run();
return 0;

public sealed record CreateJobRequest(string Title);
public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record BackendWork(string Student, string Backend, int ProcessId, long Calls,
    int TasksReceived, int TasksProcessed);

public sealed class BackendReachableCheck(IHttpClientFactory factory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            using var response = await factory.CreateClient("BackendNoRetry").GetAsync("/health", ct);
            return response.StatusCode == HttpStatusCode.OK
                ? HealthCheckResult.Healthy("Backend tra loi 200")
                : HealthCheckResult.Unhealthy($"Backend tra {(int)response.StatusCode}");
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy("Khong goi duoc Backend", ex);
        }
    }
}
