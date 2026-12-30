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
            durable: false,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            var slip = JsonSerializer.Deserialize<MaterialSlipMessage>(json, JsonOptions);

            if (slip is not null)
            {
                Console.WriteLine(
                    $"Phiếu lĩnh vật tư | Mã phiếu: {slip.SlipId} | Mã mặt hàng: {slip.ItemCode} | Số lượng: {slip.Quantity}");
            }

            return Task.CompletedTask;
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: true,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}'...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Dừng worker bình thường khi nhận tín hiệu hủy.
        }
    }
}
