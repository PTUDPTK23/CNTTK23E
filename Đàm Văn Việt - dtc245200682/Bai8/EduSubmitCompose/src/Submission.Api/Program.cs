using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();
var app = builder.Build();
app.MapHealthChecks("/health");
app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay.");
app.MapPost("/api/submissions", async (SubmitAssignmentRequest request,
    SubmissionStore store, RabbitMqPublisher publisher, CancellationToken ct) =>
{
    if (request.AssignmentId <= 0 || string.IsNullOrWhiteSpace(request.StudentId)
        || string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest(new { error = "AssignmentId > 0, StudentId va AnswerText bat buoc." });
    var id = store.Create();
    try
    {
        await publisher.PublishAsync(new GradingJobMessage(id, request.AssignmentId,
            request.StudentId, request.AnswerText, DateTimeOffset.UtcNow), ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        store.Remove(id);
        app.Logger.LogError(ex, "Khong day duoc job {Id}", id);
        return Results.Problem("Khong ket noi duoc RabbitMQ.", statusCode: 503);
    }
    app.Logger.LogInformation("{Tag} Nhan bai {Id}, da day job", StudentInfo.Tag, id);
    return Results.Accepted($"/api/submissions/{id}",
        new SubmissionAcceptedResponse(id, "Processing", $"/api/submissions/{id}"));
});
app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.Exists(submissionId)
        ? Results.Ok(new SubmissionStatusResponse(submissionId, "Processing"))
        : Results.NotFound());
app.Run();
return 0;

public sealed class SubmissionStore
{
    private int _next = StudentInfo.SubmissionIdBase;
    private readonly ConcurrentDictionary<int, byte> _items = new();
    public int Create() { var id = Interlocked.Increment(ref _next); _items[id] = 0; return id; }
    public bool Exists(int id) => _items.ContainsKey(id);
    public void Remove(int id) => _items.TryRemove(id, out _);
}

public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    public async Task PublishAsync(GradingJobMessage job, CancellationToken ct)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:HostName"] ?? "localhost",
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        await channel.QueueDeclareAsync(MessagingNames.GradingQueue, true, false, false,
            cancellationToken: ct);
        var properties = new BasicProperties
        {
            ContentType = "application/json", Persistent = true,
            MessageId = job.SubmissionId.ToString()
        };
        await channel.BasicPublishAsync("", MessagingNames.GradingQueue, false,
            properties, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job)), ct);
        await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange,
            ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: ct);
        var received = new SubmissionReceivedEvent(job.SubmissionId, job.AssignmentId,
            job.StudentId, job.SubmittedAt);
        await channel.BasicPublishAsync(MessagingNames.SubmissionEventsExchange,
            MessagingNames.SubmissionReceivedRoutingKey, false, properties,
            Encoding.UTF8.GetBytes(JsonSerializer.Serialize(received)), ct);
    }
}
