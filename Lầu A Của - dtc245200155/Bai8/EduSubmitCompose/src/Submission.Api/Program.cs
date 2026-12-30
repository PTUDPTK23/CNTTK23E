using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

// Vung 0: Tu kham suc khoe cho Docker HEALTHCHECK (thay cho curl)
if (args.Contains("--health"))
{
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';')[0] ?? "8080";
        var r = await probe.GetAsync($"http://localhost:{port}/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: true, reloadOnChange: true)
    .AddEnvironmentVariables();

builder.Services.AddHealthChecks();
builder.Services.AddSingleton<SubmissionRabbitMqPublisher>();

var app = builder.Build();

var nextSubmissionId = StudentInfo.SubmissionIdBase; // 15500 -> bai dau tien = 15501
var submissions = new ConcurrentDictionary<int, SubmissionStatusResponse>();

// Ca 1: /health
app.MapHealthChecks("/health");

// Thong tin service, MSSV va ten container (machine)
app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.Api",
    student = StudentInfo.Mssv,
    fullName = StudentInfo.FullName,
    machine = Environment.MachineName,
    firstSubmissionId = StudentInfo.SubmissionIdBase + 1,
    queue = MessagingNames.GradingQueue,
    status = "running"
}));

// Ca 4, Ca 8, Ca 9: POST /api/submissions
app.MapPost("/api/submissions", async (
    HttpRequest httpRequest,
    SubmissionRabbitMqPublisher publisher,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    SubmitAssignmentRequest? request;
    try
    {
        request = await httpRequest.ReadFromJsonAsync<SubmitAssignmentRequest>(cancellationToken: ct);
    }
    catch (JsonException ex)
    {
        return Results.BadRequest(new
        {
            student = StudentInfo.Mssv,
            error = "INVALID_JSON",
            message = $"JSON khong hop le: {ex.Message}"
        });
    }

    if (request is null ||
        request.AssignmentId <= 0 ||
        string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new
        {
            student = StudentInfo.Mssv,
            error = "VALIDATION_ERROR",
            message = "AssignmentId phai > 0, StudentId va AnswerText khong duoc de trong."
        });
    }

    var submissionId = Interlocked.Increment(ref nextSubmissionId);
    var submittedAt = DateTimeOffset.UtcNow;

    var job = new GradingJobMessage(
        SubmissionId: submissionId,
        AssignmentId: request.AssignmentId,
        StudentId: request.StudentId.Trim(),
        AnswerText: request.AnswerText.Trim(),
        SubmittedAt: submittedAt);

    var statusRecord = new SubmissionStatusResponse(
        SubmissionId: submissionId,
        AssignmentId: job.AssignmentId,
        StudentId: job.StudentId,
        Status: "Processing",
        SubmittedAt: submittedAt);

    // Luu trang thai Processing truoc khi gui RabbitMQ (de PT3 minh hoa bai ket Processing khi broker dung)
    submissions[submissionId] = statusRecord;

    // Day GradingJobMessage vao hang doi ben edusubmit.grading.jobs (KHONG goi truc tiep Notification.Api)
    await publisher.PublishJobAsync(job, ct);

    logger.LogInformation(
        "{Tag} [Submission.Api] Tiep nhan submission {Id} (SV={StudentId}, Assignment={AssignmentId}) -> 202 Processing.",
        StudentInfo.Tag, submissionId, job.StudentId, job.AssignmentId);

    var statusUrl = $"/api/submissions/{submissionId}";
    return Results.Accepted(statusUrl, new SubmissionAcceptedResponse(
        SubmissionId: submissionId,
        Status: "Processing",
        StatusUrl: statusUrl,
        SubmittedAt: submittedAt));
});

// Ca 6 & Ca 7: GET /api/submissions/{submissionId}
app.MapGet("/api/submissions/{submissionId:int}", (int submissionId) =>
{
    if (!submissions.TryGetValue(submissionId, out var status))
    {
        return Results.NotFound(new
        {
            student = StudentInfo.Mssv,
            error = "SUBMISSION_NOT_FOUND",
            message = $"Khong tim thay bai nop #{submissionId}"
        });
    }

    return Results.Ok(status);
});

await app.RunAsync();
return 0;

sealed class SubmissionRabbitMqPublisher : IAsyncDisposable
{
    private readonly string _hostName;
    private readonly string _userName;
    private readonly string _password;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    private IConnection? _connection;
    private IChannel? _channel;

    public SubmissionRabbitMqPublisher(IConfiguration config)
    {
        _hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName")
            ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
            ?? config["RabbitMq:HostName"]
            ?? "localhost";
        _userName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "guest";
        _password = Environment.GetEnvironmentVariable("RABBITMQ_PASSWORD") ?? "guest";
    }

    private async Task<IChannel> EnsureChannelAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true } && _channel is { IsOpen: true })
            return _channel;

        await DisposeCurrentAsync();

        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            UserName = _userName,
            Password = _password,
            ClientProvidedName = StudentInfo.ClientName("Submission.Api")
        };

        _connection = await factory.CreateConnectionAsync(ct);
        _channel = await _connection.CreateChannelAsync(cancellationToken: ct);

        await _channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: ct);

        return _channel;
    }

    public async Task PublishJobAsync(GradingJobMessage job, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var channel = await EnsureChannelAsync(ct);

            var jobBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job, _jsonOptions));
            var jobProps = new BasicProperties
            {
                MessageId = $"job-{StudentInfo.Last4}-{job.SubmissionId}",
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent
            };

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: MessagingNames.GradingQueue,
                mandatory: false,
                basicProperties: jobProps,
                body: jobBody,
                cancellationToken: ct);
        }
        catch
        {
            await DisposeCurrentAsync();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task DisposeCurrentAsync()
    {
        if (_channel is not null) { try { await _channel.DisposeAsync(); } catch { } _channel = null; }
        if (_connection is not null) { try { await _connection.DisposeAsync(); } catch { } _connection = null; }
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeCurrentAsync();
        _gate.Dispose();
    }
}
