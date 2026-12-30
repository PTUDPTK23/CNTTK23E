using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

using var loggerFactory = LoggerFactory.Create(logging => logging.AddSimpleConsole());
await MaterialsWorker.RunAsync(loggerFactory.CreateLogger("MaterialsWorker"), CancellationToken.None);

public static class MaterialsWorker
{
    private const string Queue = "workshop.materials";

    public static async Task RunAsync(ILogger logger, CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                var message = JsonSerializer.Deserialize<MaterialIssueMessage>(json)
                    ?? throw new JsonException("Empty message");
                Console.WriteLine($"Phiếu {message.ReceiptCode} | Mặt hàng: {message.ItemCode} | Số lượng: {message.Quantity}");
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Invalid JSON message; rejecting without requeue.");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(Queue, autoAck: false, consumer, stoppingToken);
        logger.LogInformation("Consuming material issues from {Queue} on localhost RabbitMQ", Queue);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

public sealed record MaterialIssueMessage(string ReceiptCode, string ItemCode, int Quantity);
