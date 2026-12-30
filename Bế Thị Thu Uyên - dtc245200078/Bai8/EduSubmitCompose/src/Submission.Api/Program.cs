// ===== BÃ i 7 â€“ PI 7.3 + BT1: Submission.Api =====
// Äáº©y job vÃ o hÃ ng Ä‘á»£i cÃ´ng viá»‡c VÃ€ phÃ¡t thÃªm sá»± kiá»‡n submission.received lÃªn exchange.
// Cháº¡y: dotnet run --project src/Submission.Api   (cá»•ng 5200, xem Properties/launchSettings.json)
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

if (args.Contains("--health"))
{
    using var hc = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        var r = hc.GetAsync("http://localhost:8080/health").GetAwaiter().GetResult();
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch { return 1; }
}
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

builder.Services.AddHealthChecks();
var app = builder.Build();

app.MapGet("/", () => $"Submission.Api (Bai 7) {StudentInfo.Tag} dang chay.");

// POST: nháº­n bÃ i -> tráº¡ng thÃ¡i Processing -> publish job -> phÃ¡t sá»± kiá»‡n submission.received -> 202 Accepted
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

    await publisher.PublishAsync(job, cancellationToken);

    // Má»šI (BT1): phÃ¡t thÃªm sá»± kiá»‡n submission.received lÃªn exchange
    var receivedEvent = new SubmissionReceivedEvent(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        now);

    await publisher.PublishReceivedEventAsync(receivedEvent, cancellationToken);

    app.Logger.LogInformation("{Tag} Nhan bai {SubmissionId}, da day job va phat event submission.received",
        StudentInfo.Tag, submissionId);

    // 202 = "Ä‘Ã£ tiáº¿p nháº­n, káº¿t quáº£ chÆ°a cÃ³" (khÃ¡c 200 = "Ä‘Ã¢y lÃ  káº¿t quáº£")
    return Results.Accepted(
        $"/api/submissions/{submissionId}",
        new SubmissionAcceptedResponse(
            submissionId,
            "Processing",
            $"/api/submissions/{submissionId}"));
});

// GET: há»i tráº¡ng thÃ¡i (váº«n Processing: káº¿t quáº£ cháº¥m Ä‘i theo Sá»° KIá»†N tá»›i Notification.Api, khÃ´ng quay vá» Ä‘Ã¢y)
app.MapGet("/api/submissions/{submissionId:int}", (
    int submissionId,
    SubmissionStore store) =>
{
    var status = store.GetStatus(submissionId);

    return status is null
        ? Results.NotFound()
        : Results.Ok(new SubmissionStatusResponse(submissionId, status));
});

app.MapHealthChecks("/health");
app.Run();
return 0;

// Kho tráº¡ng thÃ¡i trong bá»™ nhá»› (há»‡ thá»‘ng tháº­t: CSDL)
public sealed class SubmissionStore
{
    private int _nextSubmissionId = StudentInfo.SubmissionIdBase;   // MSSV ...0078 -> 7801, 7802...
    private readonly ConcurrentDictionary<int, string> _statuses = new();

    public int CreateProcessingSubmission()
    {
        var submissionId = Interlocked.Increment(ref _nextSubmissionId);   // an toÃ n khi nhiá»u request cÃ¹ng lÃºc
        _statuses[submissionId] = "Processing";
        return submissionId;
    }

    public string? GetStatus(int submissionId) =>
        _statuses.GetValueOrDefault(submissionId);
}

// Gá»­i thÃ´ng Ä‘iá»‡p vÃ o RabbitMQ. Báº£n há»c táº­p: má»—i láº§n gá»­i má»Ÿ connection + channel má»›i cho dá»… Ä‘á»c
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

    // Má»šI (BT1): publish sá»± kiá»‡n submission.received lÃªn Topic Exchange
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
