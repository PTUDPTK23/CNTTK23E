using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

public sealed record MaterialSlipMessage(string SlipId, string ItemCode, int Quantity);

public sealed class MaterialWorker : BackgroundService
{
    private const string QueueName = "workshop.materials";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var body = ea.Body.ToArray();
            var rawJson = Encoding.UTF8.GetString(body);

            try
            {
                var slip = JsonSerializer.Deserialize<MaterialSlipMessage>(rawJson, JsonOptions);
                if (slip is null || string.IsNullOrWhiteSpace(slip.SlipId) || string.IsNullOrWhiteSpace(slip.ItemCode))
                {
                    throw new JsonException("Thiếu trường bắt buộc trong JSON phiếu vật tư.");
                }

                Console.WriteLine($"Phiếu: {slip.SlipId} | Mã mặt hàng: {slip.ItemCode} | Số lượng: {slip.Quantity}");

                await channel.BasicAckAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine($"[Lỗi JSON] Từ chối thông điệp (requeue=false): {ex.Message}");
                await channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}'...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Graceful shutdown
        }
    }
}
