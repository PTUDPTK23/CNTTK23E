// ===== Bài 8 – Submission.Api (từ Bài 7, đã thêm /health và tên máy) =====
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
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();
app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

app.MapPost("/api/submissions", async (
    CreateSubmissionRequest req,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    var submission = store.Create(req);
    logger.LogInformation("{Tag} Nhan bai nop #{SubmissionId} cua {StudentId} -> status={Status}",
        StudentInfo.Tag, submission.SubmissionId, submission.StudentId, submission.Status);

    var job = new SubmissionJob(
        submission.SubmissionId,
        submission.AssignmentId,
        submission.StudentId,
        submission.AnswerText,
        submission.CreatedAt);

    await publisher.PublishJobAsync(job, ct);
    return Results.Accepted($"/api/submissions/{submission.SubmissionId}", submission);
});

app.MapGet("/api/submissions/{id:int}", (int id, SubmissionStore store) =>
{
    var item = store.Get(id);
    return item is not null ? Results.Ok(item) : Results.NotFound(new { error = $"Khong tim thay submission {id}" });
});

app.Run();
return 0;

public sealed record SubmissionRecord(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    string Status,
    DateTimeOffset CreatedAt);

public sealed class SubmissionStore
{
    private int _nextId = StudentInfo.IdBase;
    private readonly ConcurrentDictionary<int, SubmissionRecord> _items = new();

    public SubmissionRecord Create(CreateSubmissionRequest req)
    {
        var id = Interlocked.Increment(ref _nextId);
        var record = new SubmissionRecord(id, req.AssignmentId, req.StudentId, req.AnswerText, "Processing", DateTimeOffset.UtcNow);
        _items[id] = record;
        return record;
    }

    public SubmissionRecord? Get(int id) => _items.TryGetValue(id, out var r) ? r : null;
}

public sealed class RabbitMqPublisher(IConfiguration configuration, ILogger<RabbitMqPublisher> logger) : IAsyncDisposable
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    private async Task<IChannel> EnsureChannelAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true } && _channel is { IsOpen: true })
            return _channel;

        await _lock.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true } && _channel is { IsOpen: true })
                return _channel;

            if (_channel is not null) await _channel.DisposeAsync();
            if (_connection is not null) await _connection.DisposeAsync();

            var factory = new ConnectionFactory
            {
                HostName = _hostName,
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
                ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
            };

            _connection = await factory.CreateConnectionAsync(ct);
            _channel = await _connection.CreateChannelAsync(cancellationToken: ct);
            await _channel.QueueDeclareAsync(
                queue: EduSubmitTopology.GradingJobsQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: ct);

            logger.LogInformation("{Tag} Da ket noi RabbitMQ tai {HostName}", StudentInfo.Tag, _hostName);
            return _channel;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task PublishJobAsync(SubmissionJob job, CancellationToken ct)
    {
        var channel = await EnsureChannelAsync(ct);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
        var props = new BasicProperties { Persistent = true, ContentType = "application/json" };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: EduSubmitTopology.GradingJobsQueue,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: ct);

        logger.LogInformation("{Tag} Da gui job #{SubmissionId} vao queue {Queue}",
            StudentInfo.Tag, job.SubmissionId, EduSubmitTopology.GradingJobsQueue);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        _lock.Dispose();
    }
}
