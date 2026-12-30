using System.Collections.Concurrent;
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
builder.Services.AddSingleton<RabbitMqSubmissionPublisher>();
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();
app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqSubmissionPublisher publisher,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    if (request.AssignmentId <= 0)
        return Results.BadRequest(new { error = "assignmentId phai lon hon 0." });

    if (string.IsNullOrWhiteSpace(request.StudentId))
        return Results.BadRequest(new { error = "studentId khong duoc de trong." });

    if (string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest(new { error = "answerText khong duoc de trong." });

    var submission = store.Create(request);

    var gradingJob = new GradingJobMessage(
        SubmissionId: submission.SubmissionId,
        AssignmentId: submission.AssignmentId,
        StudentId: submission.StudentId,
        AnswerText: request.AnswerText.Trim(),
        SubmittedAt: submission.SubmittedAt);

    var receivedEvent = new SubmissionReceivedEvent(
        SubmissionId: submission.SubmissionId,
        AssignmentId: submission.AssignmentId,
        StudentId: submission.StudentId,
        ReceivedAt: submission.SubmittedAt);

    try
    {
        await publisher.PublishSubmissionAsync(gradingJob, receivedEvent, ct);
    }
    catch (Exception ex)
    {
        store.Remove(submission.SubmissionId);
        logger.LogError(ex, "{Tag} Khong the day job/su kien cho submission #{Id} len RabbitMQ.",
            StudentInfo.Tag, submission.SubmissionId);
        throw;
    }

    var statusUrl = $"/api/submissions/{submission.SubmissionId}";
    logger.LogInformation(
        "{Tag} Da tiep nhan submission #{Id} cua {StudentId}, day job vao '{Queue}' va phat '{RoutingKey}'.",
        StudentInfo.Tag,
        submission.SubmissionId,
        submission.StudentId,
        MessagingNames.GradingQueue,
        MessagingNames.SubmissionReceivedRoutingKey);

    var response = new SubmissionAcceptedResponse(
        SubmissionId: submission.SubmissionId,
        Status: submission.Status,
        StatusUrl: statusUrl,
        SubmittedAt: submission.SubmittedAt);

    return Results.Accepted(statusUrl, response);
});

app.MapGet("/api/submissions/{id:int}", (int id, SubmissionStore store) =>
{
    return store.TryGet(id, out var submission)
        ? Results.Ok(submission)
        : Results.NotFound(new { error = $"Khong tim thay bai nop #{id}." });
});

app.Run();
return 0;

sealed class SubmissionStore
{
    private int _nextId = StudentInfo.SubmissionIdBase;
    private readonly ConcurrentDictionary<int, SubmissionStatusResponse> _items = new();

    public SubmissionStatusResponse Create(SubmitAssignmentRequest request)
    {
        var id = Interlocked.Increment(ref _nextId);
        var item = new SubmissionStatusResponse(
            SubmissionId: id,
            AssignmentId: request.AssignmentId,
            StudentId: request.StudentId.Trim(),
            Status: "Processing",
            SubmittedAt: DateTimeOffset.UtcNow);

        _items[id] = item;
        return item;
    }

    public bool TryGet(int id, out SubmissionStatusResponse? submission) =>
        _items.TryGetValue(id, out submission);

    public void Remove(int id) => _items.TryRemove(id, out _);
}

sealed class RabbitMqSubmissionPublisher(IConfiguration configuration)
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";

    public async Task PublishSubmissionAsync(
        GradingJobMessage job,
        SubmissionReceivedEvent receivedEvent,
        CancellationToken ct)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };

        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        await channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: ct);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: ct);

        var props = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };

        var jobBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: MessagingNames.GradingQueue,
            mandatory: false,
            basicProperties: props,
            body: jobBody,
            cancellationToken: ct);

        // BT1: phat them su kien submission.received de Analytics.Worker thong ke
        var receivedBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(receivedEvent));
        await channel.BasicPublishAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionReceivedRoutingKey,
            mandatory: false,
            basicProperties: props,
            body: receivedBody,
            cancellationToken: ct);
    }
}
