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
builder.Services.AddSingleton<RabbitMqPublisher>();
builder.Services.AddHealthChecks();   // Bài 8 – Mã nguồn 8.8

var app = builder.Build();
app.MapHealthChecks("/health");       // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

app.MapPost("/api/submissions", (CreateSubmissionRequest req, SubmissionStore store, RabbitMqPublisher publisher, ILogger<Program> log) =>
{
    var id = store.NextId();
    var record = new SubmissionRecord(id, req.AssignmentId, req.StudentId, req.AnswerText, "Processing", DateTimeOffset.UtcNow);
    store.Save(record);

    var job = new GradingJobMessage(record.SubmissionId, record.AssignmentId, record.StudentId, record.AnswerText, record.SubmittedAt);
    publisher.PublishJob(job);
    log.LogInformation("{Tag} [{Time:HH:mm:ss}] Da nhan submission {Id} (student={StudentId}), gui vao {Queue}",
        StudentInfo.Tag, DateTime.Now, record.SubmissionId, record.StudentId, MessagingTopology.GradingJobsQueue);

    return Results.Accepted($"/api/submissions/{record.SubmissionId}", record);
});

app.MapGet("/api/submissions/{id:int}", (int id, SubmissionStore store) =>
{
    return store.TryGet(id, out var record)
        ? Results.Ok(record)
        : Results.NotFound(new { message = $"Khong tim thay submission {id}" });
});

app.Run();
return 0;

public sealed class SubmissionStore
{
    private int _nextId = StudentInfo.IdBase;
    private readonly ConcurrentDictionary<int, SubmissionRecord> _items = new();

    public int NextId() => Interlocked.Increment(ref _nextId);
    public void Save(SubmissionRecord record) => _items[record.SubmissionId] = record;
    public bool TryGet(int id, out SubmissionRecord? record) => _items.TryGetValue(id, out record);
}

public sealed class RabbitMqPublisher(IConfiguration configuration) : IDisposable
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";
    private readonly object _lock = new();
    private IConnection? _connection;
    private IModel? _channel;

    public void PublishJob(GradingJobMessage job)
    {
        lock (_lock)
        {
            if (_connection is not { IsOpen: true } || _channel is not { IsOpen: true })
            {
                var factory = new ConnectionFactory
                {
                    HostName = _hostName,
                    AutomaticRecoveryEnabled = true
                };
                _connection = factory.CreateConnection($"Submission.Api-{StudentInfo.Mssv}");
                _channel = _connection.CreateModel();
                _channel.QueueDeclare(
                    queue: MessagingTopology.GradingJobsQueue,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null);
            }

            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
            var props = _channel.CreateBasicProperties();
            props.Persistent = true;
            props.ContentType = "application/json";

            _channel.BasicPublish(
                exchange: string.Empty,
                routingKey: MessagingTopology.GradingJobsQueue,
                basicProperties: props,
                body: body);
        }
    }

    public void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
    }
}
