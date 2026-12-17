using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

public sealed class TaskQueueWorker : BackgroundService
{
    private const string QueueName = "task_queue";
    private readonly ILogger<TaskQueueWorker> logger;

    public TaskQueueWorker(ILogger<TaskQueueWorker> logger)
    {
        this.logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            UserName = "guest",
            Password = "guest",
            AutomaticRecoveryEnabled = true
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(0, 1, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                var workItem = JsonSerializer.Deserialize<WorkItem>(eventArgs.Body.Span)
                    ?? throw new JsonException("Thong diep rong.");

                logger.LogInformation(
                    "[Worker] dang xu ly {Name} ({DurationMs} ms)",
                    workItem.Name,
                    workItem.DurationMs);

                await Task.Delay(workItem.DurationMs, stoppingToken);

                // Chi ACK sau khi xu ly xong.
                await channel.BasicAckAsync(eventArgs.DeliveryTag, false, CancellationToken.None);
                logger.LogInformation("[Worker] da lam xong {Name}; ACK", workItem.Name);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Khong ACK khi ung dung dang dung.
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[Worker] xu ly that bai; NACK va requeue");
                await channel.BasicNackAsync(eventArgs.DeliveryTag, false, true, CancellationToken.None);
            }
        };

        await channel.BasicConsumeAsync(QueueName, false, consumer, stoppingToken);
        logger.LogInformation("[Worker] dang cho thong diep tai queue {QueueName}", QueueName);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
