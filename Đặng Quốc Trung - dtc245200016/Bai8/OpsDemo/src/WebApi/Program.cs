using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;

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
var runMode = builder.Configuration["RunMode"] ?? "(khong co)";
builder.Services.AddHealthChecks();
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
        options.Retry.OnRetry = args =>
        {
            var reason = args.Outcome.Exception?.GetType().Name
                ?? $"HTTP {(int)args.Outcome.Result!.StatusCode}";
            retryLogger?.LogWarning("{Tag} Thu lai lan {Attempt} sau {Ms} ms. Ly do: {Reason}",
                StudentInfo.Tag, args.AttemptNumber + 1, (int)args.RetryDelay.TotalMilliseconds, reason);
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
app.MapGet("/health/ready", async (IHttpClientFactory factory, CancellationToken ct) =>
{
    try
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        using var response = await factory.CreateClient("BackendNoRetry").GetAsync("/health", timeout.Token);
        return response.IsSuccessStatusCode ? Results.Ok("Healthy") : Results.StatusCode(503);
    }
    catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
    {
        return Results.StatusCode(503);
    }
});
app.MapGet("/", () => $"WebApi (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapGet("/api/config", () => Results.Ok(new
    { student = StudentInfo.Mssv, runMode, backendUrl, machine = Environment.MachineName }));
app.MapPost("/admin/fault", async (FaultRequest fault, IHttpClientFactory factory, CancellationToken ct) =>
{
    using var response = await factory.CreateClient("Backend").PostAsJsonAsync("/admin/fault", fault, ct);
    return Results.Content(await response.Content.ReadAsStringAsync(ct), "application/json",
        statusCode: (int)response.StatusCode);
});

async Task<(int Code, JsonElement? Body, long Ms)> CallBackend(
    string path, HttpMethod method, object? payload, CancellationToken ct, string? key = null)
{
    var clock = Stopwatch.StartNew();
    var client = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("Backend");
    try
    {
        using var message = new HttpRequestMessage(method, path);
        if (payload is not null)
            message.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        if (!string.IsNullOrWhiteSpace(key)) message.Headers.Add("Idempotency-Key", key);
        using var response = await client.SendAsync(message, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return ((int)response.StatusCode,
            string.IsNullOrWhiteSpace(body) ? null : JsonSerializer.Deserialize<JsonElement>(body),
            clock.ElapsedMilliseconds);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
        or TimeoutRejectedException or BrokenCircuitException)
    {
        app.Logger.LogError("{Tag} Goi Backend that bai sau {Ms} ms: {Reason}",
            StudentInfo.Tag, clock.ElapsedMilliseconds, ex.GetType().Name);
        return (503, null, clock.ElapsedMilliseconds);
    }
}

app.MapGet("/api/status", async (CancellationToken ct) =>
{
    var result = await CallBackend("/api/work", HttpMethod.Get, null, ct);
    return result.Code == 200
        ? Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName,
            elapsedMs = result.Ms, backend = result.Body })
        : Results.Problem("Backend khong tra loi", statusCode: 503);
});
var next = StudentInfo.IdBase;
app.MapPost("/api/jobs", async (JobRequest request, HttpRequest httpRequest, CancellationToken ct) =>
{
    var jobId = Interlocked.Increment(ref next);
    var key = httpRequest.Headers["Idempotency-Key"].ToString();
    var result = await CallBackend("/api/tasks", HttpMethod.Post,
        new BackendTask(jobId, request.Title), ct, key);
    return Results.Json(new { student = StudentInfo.Mssv, jobId, idempotencyKey = key,
        elapsedMs = result.Ms, backend = result.Body }, statusCode: result.Code);
});
app.Run();
return 0;

public sealed record JobRequest(string Title);
public sealed record BackendTask(int JobId, string Title);
public sealed record FaultRequest(string Mode, int Count = 1, int DelayMs = 3000);
