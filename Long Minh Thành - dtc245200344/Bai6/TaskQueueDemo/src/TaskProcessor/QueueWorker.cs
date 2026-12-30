using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker(
    IConnection connection,
    IConfiguration configuration,
    ILogger<QueueWorker> logger) : BackgroundService
{
    private int _processedCount;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerName = configuration["Worker:Name"] ?? "W1";
        var delaySeconds = configuration.GetValue("Worker:DelaySeconds", 2);
        var prefetchCount = configuration.GetValue<ushort>("Worker:PrefetchCount", 1);

        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken); // (1)
        await channel.QueueDeclareAsync(QueueNames.TaskQueue, durable: true,
            exclusive: false, autoDelete: false, cancellationToken: stoppingToken);                      // (2)
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: prefetchCount, global: false,
            cancellationToken: stoppingToken);

        logger.LogInformation("[{WorkerName}] San sang nhan viec tu '{Queue}'", workerName, QueueNames.TaskQueue);

        var consumer = new AsyncEventingBasicConsumer(channel);                                          // (3)
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            TaskMessage? task;
            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(json);
            }
            catch (JsonException)
            {
                // 3 hong: JSON khong hop le -> bo (requeue: false)
                Console.WriteLine($"[{workerName}] Thong diep hong, tu choi (nack, requeue=false): {json}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                return;
            }

            if (task is null)
            {
                // 3 hong: payload null -> bo (requeue: false)
                Console.WriteLine($"[{workerName}] Thong diep hong (null), tu choi (nack, requeue=false): {json}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                return;
            }

            try
            {
                if (task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) && !ea.Redelivered)
                {
                    throw new InvalidOperationException("Simulated temporary failure on first delivery");
                }

                var redeliverLabel = ea.Redelivered ? " (GIAO LAI)" : string.Empty;
                Console.WriteLine($"[{workerName}] Nhan {task.TaskId}: {task.TaskName}{redeliverLabel} -> dang xu ly {delaySeconds}s...");

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);

                // 1 xong: xu ly thanh cong -> xac nhan xoa khoi queue
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                var total = Interlocked.Increment(ref _processedCount);
                Console.WriteLine($"[{workerName}] Xong {task.TaskId} -> ack. Tong da xu ly: {total}");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // 2 tam: worker dang dung giua chung -> tra lai queue
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
            }
            catch (Exception)
            {
                // 2 tam: loi tam thoi -> tra lai queue de thu lai
                Console.WriteLine($"[{workerName}] {task.TaskId} loi tam thoi -> nack, requeue=true (tra lai hang doi)");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(QueueNames.TaskQueue,
            autoAck: false, consumer: consumer, cancellationToken: stoppingToken);                       // (4)

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);                                           // (5)
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown
        }
    }
}
