using System.Net.Http;
using BackendWorker;
using OpsDemo;

if (args.Contains("--health", StringComparer.Ordinal))
{
    using var healthClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
    try
    {
        var healthResponse = await healthClient.GetAsync("http://127.0.0.1:5100/health");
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
builder.Services.AddSingleton<JobQueue>();
builder.Services.AddSingleton<FaultController>();
builder.Services.AddHostedService<Worker>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new { service = "BackendWorker", studentId = StudentInfo.Mssv }));
app.MapGet("/health", () => Results.Text("Healthy"));
app.MapGet("/api/status", async (FaultController faults, CancellationToken cancellationToken) =>
{
    if (faults.TryConsume("fail", out _))
    {
        return Results.Json(
            new { status = "Unavailable", studentId = StudentInfo.Mssv },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    if (faults.TryConsume("slow", out var delayMs))
    {
        await Task.Delay(delayMs, CancellationToken.None);
    }

    cancellationToken.ThrowIfCancellationRequested();
    return Results.Ok(new { status = "Healthy", studentId = StudentInfo.Mssv });
});

app.MapPost("/admin/fault", (FaultRequest request, FaultController faults) =>
{
    if (!IsValidFault(request.Mode) || request.Count is < 0 or > 100 || request.DelayMs is < 0 or > 30000)
    {
        return Results.BadRequest(new { error = "Use mode fail, slow, or lose-reply; count 0-100 and delayMs 0-30000." });
    }

    faults.Configure(request.Mode, request.Count, request.DelayMs);
    app.Logger.LogWarning(
        "{Tag} Fault configured: mode={Mode}, count={Count}, delayMs={DelayMs}",
        StudentInfo.Tag,
        request.Mode,
        request.Count,
        request.DelayMs);
    return Results.Ok(new { request.Mode, request.Count, request.DelayMs });
});

app.MapDelete("/admin/fault", (FaultController faults) =>
{
    faults.Reset();
    return Results.Ok(new { status = "faults cleared" });
});

app.MapPost("/api/jobs", (JobRequest request, HttpRequest httpRequest, JobQueue queue, FaultController faults) =>
{
    if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 200)
    {
        return Results.BadRequest(new { error = "Title is required and must be at most 200 characters." });
    }

    var key = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
    if (request.WorkSeconds is < 0 or > 30)
    {
        return Results.BadRequest(new { error = "workSeconds must be between 0 and 30." });
    }

    var (job, duplicate) = queue.Enqueue(request.Title, key, request.WorkSeconds);

    if (faults.TryConsume("lose-reply", out _))
    {
        app.Logger.LogWarning(
            "{Tag} Job {JobId} was accepted, but its reply was intentionally lost.",
            StudentInfo.Tag,
            job.JobId);
        return Results.Json(
            new { error = "Simulated lost reply after accepting the job.", job.JobId },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    return Results.Accepted(
        $"/api/jobs/{job.JobId}",
        new { job, duplicate });
});

app.MapGet("/api/jobs", (JobQueue queue) =>
    Results.Ok(new { studentId = StudentInfo.Mssv, tasks = queue.GetAll() }));

app.Run();

static bool IsValidFault(string mode) =>
    mode.Equals("fail", StringComparison.OrdinalIgnoreCase) ||
    mode.Equals("slow", StringComparison.OrdinalIgnoreCase) ||
    mode.Equals("lose-reply", StringComparison.OrdinalIgnoreCase);

internal sealed record FaultRequest(string Mode, int Count, int DelayMs = 0);

internal sealed record JobRequest(string Title, int WorkSeconds = 2);
