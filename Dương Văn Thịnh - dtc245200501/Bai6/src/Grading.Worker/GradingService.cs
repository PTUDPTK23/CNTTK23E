using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
namespace Grading.Worker;
public sealed class GradingService(ILogger<GradingService> logger, IConfiguration configuration) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:HostName"] ?? "localhost",
            UserName = configuration["RabbitMq:UserName"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest"
        };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-max-priority"] = 3 }, cancellationToken: stoppingToken);
        await channel.BasicQosAsync(0, 1, global: false, cancellationToken: stoppingToken);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var job = JsonSerializer.Deserialize<GradingJobMessage>(ea.Body.Span) ?? throw new InvalidDataException("Message body is empty.");
                var name = Environment.GetEnvironmentVariable("WORKER_NAME") ?? Environment.MachineName;
                if (ea.Redelivered)
                    logger.LogWarning("GIAO LAI submission {Id} to worker {Worker}.", job.SubmissionId, name);
                if (job.AnswerText is null)
                {
                    logger.LogError("Submission {Id} has no answerText; leaving it unacked for PT1.", job.SubmissionId);
                    return;
                }
                var delay = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var seconds) ? Math.Clamp(seconds, 0, 120) : 2;
                logger.LogInformation("[{Worker}] Nh\u1eadn b\u00e0i #{Id} (priority={Priority}), ch\u1ea5m trong {Delay}s...", name, job.SubmissionId, job.Priority, delay);
                await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken);
                var score = Math.Clamp(5 + job.AnswerText.Trim().Length / 100, 0, 10);
                await channel.QueueDeclareAsync(MessagingNames.ResultsQueue, durable: true, exclusive: false, autoDelete: false,
                    arguments: null, cancellationToken: stoppingToken);
                var result = new GradingResultMessage(job.SubmissionId, score, name, DateTimeOffset.UtcNow);
                var resultBody = JsonSerializer.SerializeToUtf8Bytes(result);
                var resultProperties = new BasicProperties
                {
                    ContentType = "application/json",
                    MessageId = job.SubmissionId.ToString(),
                    Persistent = true
                };
                await channel.BasicPublishAsync(string.Empty, MessagingNames.ResultsQueue, mandatory: true,
                    basicProperties: resultProperties, body: resultBody, cancellationToken: stoppingToken);
                logger.LogInformation("[{Worker}] \u0110\u00e3 ch\u1ea5m b\u00e0i #{Id}: score={Score}, student={Student}, priority={Priority}", name, job.SubmissionId, score, job.StudentId, job.Priority);
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex)
            {
                logger.LogError(ex, "Kh\u00f4ng x\u1eed l\u00fd \u0111\u01b0\u1ee3c message; \u0111\u01b0a l\u1ea1i v\u00e0o h\u00e0ng \u0111\u1ee3i.");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        };
        await channel.BasicConsumeAsync(MessagingNames.GradingQueue, autoAck: false, consumer, stoppingToken);
        logger.LogInformation("Grading Worker \u0111ang l\u1eafng nghe {Queue}. Nh\u1ea5n Ctrl+C \u0111\u1ec3 d\u1eebng.", MessagingNames.GradingQueue);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
