using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

// ---- Bai 8: che do tu kham cho HEALTHCHECK cua Docker ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();
builder.Services.AddHealthChecks();
var app = builder.Build();
app.MapHealthChecks("/health");
app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapPost("/api/submissions", async (SubmitAssignmentRequest request, SubmissionStore store,
    RabbitMqPublisher publisher, CancellationToken cancellationToken) =>
{
    var id = store.CreateProcessingSubmission();
    var job = new GradingJobMessage(id, request.AssignmentId, request.StudentId,
        request.AnswerText, DateTimeOffset.UtcNow);
    try
    {
        await publisher.PublishAsync(job, cancellationToken);
    }
    catch (Exception ex)
    {
        store.MarkFailed(id);
        app.Logger.LogError(ex, "{Tag} Khong gui duoc job {SubmissionId} toi RabbitMQ", StudentInfo.Tag, id);
        return Results.Problem(
            title: "Khong gui duoc job toi RabbitMQ",
            detail: $"Submission {id} bi danh dau Failed. Loi: {ex.GetType().Name} - {ex.Message}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    app.Logger.LogInformation("{Tag} Nhan bai {SubmissionId}, da day job vao hang doi", StudentInfo.Tag, id);
    return Results.Accepted($"/api/submissions/{id}",
        new SubmissionAcceptedResponse(id, "Processing", $"/api/submissions/{id}"));
});
app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
{
    var status = store.GetStatus(submissionId);
    return status is null ? Results.NotFound() : Results.Ok(new SubmissionStatusResponse(submissionId, status));
});
app.Run();
return 0;

public sealed class SubmissionStore
{
    private int _nextId = StudentInfo.SubmissionIdBase;
    private readonly ConcurrentDictionary<int, string> _statuses = new();
    public int CreateProcessingSubmission()
    {
        var id = Interlocked.Increment(ref _nextId);
        _statuses[id] = "Processing";
        return id;
    }
    public void MarkFailed(int id) => _statuses[id] = "Failed";
    public string? GetStatus(int id) => _statuses.GetValueOrDefault(id);
}

public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    public async Task PublishAsync(GradingJobMessage job, CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:HostName"] ?? "localhost",
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };
        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true, exclusive: false,
            autoDelete: false, cancellationToken: cancellationToken);
        var properties = new BasicProperties
        {
            ContentType = "application/json", MessageId = job.SubmissionId.ToString(CultureInfo.InvariantCulture),
            Persistent = true
        };
        await channel.BasicPublishAsync(string.Empty, MessagingNames.GradingQueue, mandatory: false,
            basicProperties: properties, body: Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job)),
            cancellationToken: cancellationToken);
        // BT1: phát sự kiện cho các dịch vụ quan tâm sau khi gửi job.
        await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange, ExchangeType.Topic,
            durable: true, autoDelete: false, cancellationToken: cancellationToken);
        var received = new SubmissionReceivedEvent(job.SubmissionId, job.AssignmentId, job.StudentId, job.SubmittedAt);
        await channel.BasicPublishAsync(MessagingNames.SubmissionEventsExchange,
            MessagingNames.SubmissionReceivedRoutingKey, mandatory: false,
            basicProperties: new BasicProperties { ContentType = "application/json", Persistent = true },
            body: Encoding.UTF8.GetBytes(JsonSerializer.Serialize(received)), cancellationToken: cancellationToken);
    }
}
