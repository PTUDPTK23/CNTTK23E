// Bai 7 - PI 7.3: Submission.Api - cong 5200, ma bai nop theo MSSV (12001, 12002...)
// API chi biet hang doi cong viec; API KHONG biet Notification.Api ton tai.
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

// Tu kham suc khoe cho Docker HEALTHCHECK (khong phu thuoc curl)
if (args.Contains("--health"))
{
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var r = await probe.GetAsync("http://localhost:8080/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapHealthChecks("/health");

app.MapGet("/", () => $"Submission.Api (Bai 7) {StudentInfo.Tag} dang chay.");

// POST: nhan bai -> trang thai Processing -> publish job -> 202 Accepted (khong cho cham)
app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    HttpResponse response,
    CancellationToken cancellationToken) =>
{
    var submissionId = store.CreateProcessingSubmission();
    var job = new GradingJobMessage(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        request.AnswerText,
        DateTimeOffset.UtcNow);

    // BT3: khi RabbitMQ khong san sang, danh dau Failed va tra HTTP 503 + Retry-After thay vi 500
    try
    {
        await publisher.PublishAsync(job, cancellationToken);

        var receivedEvent = new SubmissionReceivedEvent(
            submissionId,
            request.AssignmentId,
            request.StudentId,
            job.SubmittedAt);
        await publisher.PublishReceivedEventAsync(receivedEvent, cancellationToken);
    }
    catch (Exception ex)
    {
        store.MarkFailed(submissionId);
        app.Logger.LogWarning(ex,
            "{Tag} Khong day duoc bai {SubmissionId} vao RabbitMQ -> danh dau Failed, tra HTTP 503",
            StudentInfo.Tag, submissionId);

        response.Headers["Retry-After"] = "5";
        return Results.Json(new
        {
            title = "Hang doi tam thoi khong san sang",
            detail = $"Bai {submissionId} chua duoc nhan cham do RabbitMQ tam dung. Vui long thu lai sau.",
            submissionId,
            status = "Failed",
            retryAfterSeconds = 5,
            student = StudentInfo.Mssv
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    app.Logger.LogInformation("{Tag} Nhan bai {SubmissionId}, da day job va phat event submission.received",
        StudentInfo.Tag, submissionId);

    return Results.Accepted(
        $"/api/submissions/{submissionId}",
        new SubmissionAcceptedResponse(
            submissionId,
            "Processing",
            $"/api/submissions/{submissionId}"));
});

// GET: hoi trang thai (van Processing: ket qua cham di theo su kien toi Notification.Api)
app.MapGet("/api/submissions/{submissionId:int}", (
    int submissionId,
    SubmissionStore store) =>
{
    var status = store.GetStatus(submissionId);
    return status is null
        ? Results.NotFound()
        : Results.Ok(new SubmissionStatusResponse(submissionId, status));
});

app.Run();
return 0;

// Kho trang thai trong bo nho (he thong that: CSDL)
public sealed class SubmissionStore
{
    private int _nextSubmissionId = StudentInfo.SubmissionIdBase; // MSSV ...0120 -> 12001, 12002...
    private readonly ConcurrentDictionary<int, string> _statuses = new();

    public int CreateProcessingSubmission()
    {
        var submissionId = Interlocked.Increment(ref _nextSubmissionId);
        _statuses[submissionId] = "Processing";
        return submissionId;
    }

    public void MarkFailed(int submissionId)
    {
        _statuses[submissionId] = "Failed";
    }

    public string? GetStatus(int submissionId) =>
        _statuses.GetValueOrDefault(submissionId);
}

// Gui thong diep cong viec vao hang doi RabbitMQ
public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";

    public async Task PublishAsync(
        GradingJobMessage job,
        CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = job.SubmissionId.ToString(CultureInfo.InvariantCulture),
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: MessagingNames.GradingQueue,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    // BT1: Phat su kien submission.received len topic exchange (API khong biet ai nhan)
    public async Task PublishReceivedEventAsync(
        SubmissionReceivedEvent receivedEvent,
        CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(receivedEvent));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = receivedEvent.SubmissionId.ToString(CultureInfo.InvariantCulture),
            Type = nameof(SubmissionReceivedEvent),
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionReceivedRoutingKey,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }
}
