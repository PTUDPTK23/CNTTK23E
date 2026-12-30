using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using OpsDemo;

if (args.Contains("--health", StringComparer.Ordinal))
{
    using var healthClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
    try
    {
        var healthResponse = await healthClient.GetAsync("http://127.0.0.1:5000/health");
        Environment.ExitCode = healthResponse.IsSuccessStatusCode ? 0 : 1;
    }
    catch (HttpRequestException)
    {
        Environment.ExitCode = 1;
    }
    catch (TaskCanceledException)
    {
        Environment.ExitCode = 1;
    }

    return;
}

var builder = WebApplication.CreateBuilder(args);
var backendUrl =
    Environment.GetEnvironmentVariable("BACKEND_URL") ??
    builder.Configuration["Backend:BaseUrl"] ??
    "http://localhost:5100";

builder.Services.AddHttpClient("backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    client.Timeout = Timeout.InfiniteTimeSpan;
});

var app = builder.Build();
var studentId = Environment.GetEnvironmentVariable("STUDENT_ID") ?? StudentInfo.Mssv;

app.MapGet("/", () => Results.Ok(new { service = "WebApi", studentId }));
app.MapGet("/health", () => Results.Text($"Healthy {studentId}"));

app.MapGet("/health/ready", async (IHttpClientFactory clients, CancellationToken cancellationToken) =>
{
    try
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(1));
        using var response = await clients.CreateClient("backend").GetAsync("/health", timeout.Token);
        return response.IsSuccessStatusCode
            ? Results.Ok($"Healthy {studentId}")
            : Results.Text("Unhealthy", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (HttpRequestException)
    {
        return Results.Text("Unhealthy", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
        return Results.Text("Unhealthy", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/config", (IConfiguration configuration) => Results.Ok(new
{
    studentId,
    runMode = configuration["RunMode"] ?? app.Environment.EnvironmentName,
    backendUrl
}));

app.MapGet("/api/status", async (
    IHttpClientFactory clients,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    var result = await SendWithRetryAsync(
        clients.CreateClient("backend"),
        HttpMethod.Get,
        "/api/status",
        null,
        null,
        logger,
        cancellationToken);

    return Results.Json(new
    {
        studentId,
        elapsedMs = result.ElapsedMs,
        attempts = result.Attempts,
        backend = ParseJson(result.Body)
    }, statusCode: (int)result.StatusCode);
});

app.MapPost("/admin/fault", async (
    FaultRequest request,
    IHttpClientFactory clients,
    CancellationToken cancellationToken) =>
{
    using var response = await clients.CreateClient("backend")
        .PostAsJsonAsync("/admin/fault", request, cancellationToken);
    var body = await response.Content.ReadAsStringAsync(cancellationToken);
    return Results.Content(
        body,
        response.Content.Headers.ContentType?.ToString() ?? "application/json",
        Encoding.UTF8,
        (int)response.StatusCode);
});

app.MapDelete("/admin/fault", async (
    IHttpClientFactory clients,
    CancellationToken cancellationToken) =>
{
    using var response = await clients.CreateClient("backend")
        .DeleteAsync("/admin/fault", cancellationToken);
    var body = await response.Content.ReadAsStringAsync(cancellationToken);
    return Results.Content(
        body,
        response.Content.Headers.ContentType?.ToString() ?? "application/json",
        Encoding.UTF8,
        (int)response.StatusCode);
});

app.MapPost("/api/jobs", async (
    CreateJobRequest request,
    HttpRequest httpRequest,
    IHttpClientFactory clients,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 200)
    {
        return Results.BadRequest(new { error = "Title is required and must be at most 200 characters." });
    }

    var idempotencyKey = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
    var result = await SendWithRetryAsync(
        clients.CreateClient("backend"),
        HttpMethod.Post,
        "/api/jobs",
        JsonSerializer.Serialize(request),
        idempotencyKey,
        logger,
        cancellationToken);

    return Results.Content(
        result.Body,
        result.ContentType,
        Encoding.UTF8,
        (int)result.StatusCode);
});

app.MapGet("/api/jobs", async (
    IHttpClientFactory clients,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    var result = await SendWithRetryAsync(
        clients.CreateClient("backend"),
        HttpMethod.Get,
        "/api/jobs",
        null,
        null,
        logger,
        cancellationToken);

    return Results.Content(
        result.Body,
        result.ContentType,
        Encoding.UTF8,
        (int)result.StatusCode);
});

app.Run();

static async Task<RetryResult> SendWithRetryAsync(
    HttpClient client,
    HttpMethod method,
    string path,
    string? jsonBody,
    string? idempotencyKey,
    ILogger logger,
    CancellationToken requestAborted)
{
    using var totalTimeout = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
    totalTimeout.CancelAfter(TimeSpan.FromSeconds(15));
    var stopwatch = Stopwatch.StartNew();
    HttpStatusCode lastStatusCode = HttpStatusCode.BadGateway;
    var lastBody = "{\"error\":\"Backend did not respond.\"}";
    const string jsonContentType = "application/json";

    for (var attempt = 1; attempt <= 4; attempt++)
    {
        using var attemptTimeout = CancellationTokenSource.CreateLinkedTokenSource(totalTimeout.Token);
        attemptTimeout.CancelAfter(TimeSpan.FromSeconds(2));

        try
        {
            using var message = new HttpRequestMessage(method, path);
            if (jsonBody is not null)
            {
                message.Content = new StringContent(jsonBody, Encoding.UTF8, jsonContentType);
            }

            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                message.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
            }

            using var response = await client.SendAsync(message, attemptTimeout.Token);
            lastStatusCode = response.StatusCode;
            lastBody = await response.Content.ReadAsStringAsync(attemptTimeout.Token);
            var contentType = response.Content.Headers.ContentType?.ToString() ?? jsonContentType;

            if (!IsTransient(response.StatusCode) || attempt == 4)
            {
                stopwatch.Stop();
                return new RetryResult(response.StatusCode, lastBody, contentType, attempt, stopwatch.ElapsedMilliseconds);
            }

            logger.LogWarning(
                "{Tag} Retry {Attempt}: {Method} {Path} returned HTTP {StatusCode}",
                StudentInfo.Tag,
                attempt,
                method,
                path,
                (int)response.StatusCode);
        }
        catch (OperationCanceledException) when (!totalTimeout.IsCancellationRequested)
        {
            lastStatusCode = HttpStatusCode.GatewayTimeout;
            lastBody = "{\"error\":\"Backend attempt timed out.\"}";
            logger.LogWarning(
                "{Tag} Retry {Attempt}: TimeoutRejectedException for {Method} {Path}",
                StudentInfo.Tag,
                attempt,
                method,
                path);
        }
        catch (HttpRequestException exception)
        {
            lastStatusCode = HttpStatusCode.BadGateway;
            lastBody = JsonSerializer.Serialize(new { error = exception.GetType().Name });
            logger.LogWarning(
                exception,
                "{Tag} Retry {Attempt}: backend connection failed for {Method} {Path}",
                StudentInfo.Tag,
                attempt,
                method,
                path);
        }

        if (attempt < 4)
        {
            var backoffMs = 500 * (1 << (attempt - 1));
            var jitterMs = Random.Shared.Next(0, 251);
            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(backoffMs + jitterMs), totalTimeout.Token);
            }
            catch (OperationCanceledException) when (totalTimeout.IsCancellationRequested)
            {
                break;
            }
        }
    }

    if (requestAborted.IsCancellationRequested)
    {
        throw new OperationCanceledException(requestAborted);
    }

    stopwatch.Stop();
    return new RetryResult(
        HttpStatusCode.ServiceUnavailable,
        lastBody,
        jsonContentType,
        4,
        stopwatch.ElapsedMilliseconds);
}

static bool IsTransient(HttpStatusCode statusCode) =>
    statusCode == HttpStatusCode.RequestTimeout ||
    (int)statusCode == 429 ||
    (int)statusCode >= 500;

static JsonElement ParseJson(string body) =>
    JsonSerializer.Deserialize<JsonElement>(body);

internal sealed record CreateJobRequest(string Title);
internal sealed record FaultRequest(string Mode, int Count, int DelayMs = 0);
internal sealed record RetryResult(
    HttpStatusCode StatusCode,
    string Body,
    string ContentType,
    int Attempts,
    long ElapsedMs);
