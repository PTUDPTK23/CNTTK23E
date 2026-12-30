using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

public sealed class MaterialIssueWorker : BackgroundService
{
    public const string QueueName = "workshop.materials";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ConnectionFactory _factory;

    public MaterialIssueWorker(IConfiguration configuration)
    {
        var hostName = configuration["RabbitMQ:HostName"]
            ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
            ?? "localhost";

        _factory = new ConnectionFactory
        {
            HostName = hostName
        };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await _factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                var payload = JsonSerializer.Deserialize<MaterialIssueMessage>(json, JsonOptions);

                if (payload is null
                    || string.IsNullOrWhiteSpace(payload.VoucherId)
                    || string.IsNullOrWhiteSpace(payload.ItemCode)
                    || payload.Quantity < 1)
                {
                    Console.Error.WriteLine(
                        $"[Từ chối] Thông điệp thiếu dữ liệu hoặc không hợp lệ (deliveryTag={ea.DeliveryTag}), requeue=false.");
                    await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
                    return;
                }

                Console.WriteLine(
                    $"Phiếu lĩnh vật tư | Mã phiếu: {payload.VoucherId} | Mã mặt hàng: {payload.ItemCode} | Số lượng: {payload.Quantity}");

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine(
                    $"[Lỗi JSON] Thông điệp sai cú pháp JSON (deliveryTag={ea.DeliveryTag}): {ex.Message}. Từ chối với requeue=false.");
                await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(
                    $"[Lỗi xử lý] Không thể xử lý thông điệp (deliveryTag={ea.DeliveryTag}): {ex.Message}. Từ chối với requeue=false.");
                await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}' trên RabbitMQ ({_factory.HostName})...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Worker đang dừng bình thường
        }
    }
}
