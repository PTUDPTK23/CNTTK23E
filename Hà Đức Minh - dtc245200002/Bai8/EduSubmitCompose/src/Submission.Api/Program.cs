// ===== Bài 7 – PI 7.3 + BT1: Submission.Api =====
// API đẩy job vào hàng đợi công việc VÀ phát sự kiện submission.received lên topic exchange.
// API KHÔNG biết Notification.Api hay Analytics.Worker tồn tại.
// Chạy: dotnet run --project src/Submission.Api (cổng 5200, xem Properties/launchSettings.json)
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

// ---- Bài 8: chế độ tự khám cho HEALTHCHECK của Docker (image aspnet không có curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();

app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"
app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

// POST: nhận bài -> trạng thái Processing -> publish job + event submission.received -> 202 Accepted
app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken cancellationToken) =>
{
    var submissionId = store.CreateProcessingSubmission();
    var now = DateTimeOffset.UtcNow;

    var job = new GradingJobMessage(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        request.AnswerText,
        now);

    try
    {
        await publisher.PublishAsync(job, cancellationToken);

        var receivedEvent = new SubmissionReceivedEvent(
            submissionId,
            request.AssignmentId,
            request.StudentId,
            now);

        await publisher.PublishReceivedEventAsync(receivedEvent, cancellationToken);
    }
    catch (Exception ex) when (ex is RabbitMQ.Client.Exceptions.BrokerUnreachableException
                                  or RabbitMQ.Client.Exceptions.ConnectFailureException
                                  or System.Net.Sockets.SocketException)
    {
        store.MarkFailed(submissionId);
        app.Logger.LogError(ex, "{Tag} Khong gui duoc bai {SubmissionId} len RabbitMQ -> Failed (503)", StudentInfo.Tag, submissionId);
        return Results.Json(new
        {
            title = "Hang doi tam thoi khong san sang",
            detail = $"Bai {submissionId} chua duoc nhan cham do hang doi tam thoi gian doan. Vui long thu lai sau.",
            retryAfterSeconds = 5
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    app.Logger.LogInformation("{Tag} Nhan bai {SubmissionId}, da day job va phat event submission.received", StudentInfo.Tag, submissionId);

    return Results.Accepted(
        $"/api/submissions/{submissionId}",
        new SubmissionAcceptedResponse(
            submissionId,
            "Processing",
            $"/api/submissions/{submissionId}"));
});

// GET: hỏi trạng thái (vẫn Processing: kết quả chấm đi theo SỰ KIỆN tới Notification.Api, không quay về đây)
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

// Kho trạng thái trong bộ nhớ (hệ thống thật: CSDL)
public sealed class SubmissionStore
{
    private int _nextSubmissionId = StudentInfo.SubmissionIdBase; // MSSV ...0002 -> 201, 202...
    private readonly ConcurrentDictionary<int, string> _statuses = new();

    public int CreateProcessingSubmission()
    {
        var submissionId = Interlocked.Increment(ref _nextSubmissionId); // an toàn khi nhiều request cùng lúc
        _statuses[submissionId] = "Processing";
        return submissionId;
    }

    public void MarkFailed(int submissionId) =>
        _statuses[submissionId] = "Failed";

    public string? GetStatus(int submissionId) =>
        _statuses.GetValueOrDefault(submissionId);
}

// Gửi thông điệp vào RabbitMQ.
public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    private readonly string _hostName =
        configuration["RabbitMq:HostName"] ?? "localhost";

    public async Task PublishAsync(
        GradingJobMessage job,
        CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };

        await using var connection =
            await factory.CreateConnectionAsync(cancellationToken);
        await using var channel =
            await connection.CreateChannelAsync(cancellationToken: cancellationToken);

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

    public async Task PublishReceivedEventAsync(
        SubmissionReceivedEvent receivedEvent,
        CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };

        await using var connection =
            await factory.CreateConnectionAsync(cancellationToken);
        await using var channel =
            await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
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
