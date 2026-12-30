using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

/// <summary>
/// Worker chạy độc lập lắng nghe hàng đợi workshop.materials.
/// </summary>
public sealed class MaterialWorker : BackgroundService
{
    public const string QueueName = "workshop.materials";

    private readonly ILogger<MaterialWorker> _logger;

    public MaterialWorker(ILogger<MaterialWorker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // Yêu cầu 7: Khai báo hàng đợi workshop.materials để worker có thể khởi động trước dịch vụ gRPC
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                var message = JsonSerializer.Deserialize<MaterialIssueMessage>(json);

                if (message is null || string.IsNullOrWhiteSpace(message.TicketId))
                {
                    _logger.LogWarning("Thông điệp thiếu trường bắt buộc, từ chối với requeue=false: {Json}", json);
                    await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: stoppingToken);
                    return;
                }

                // Yêu cầu 8: Ghi một dòng ra console gồm mã phiếu, mã mặt hàng và số lượng
                Console.WriteLine(
                    $"[CẤP VẬT TƯ] Mã phiếu: {message.TicketId} | Mã mặt hàng: {message.ItemCode} | Số lượng: {message.Quantity}");

                // Yêu cầu 10 (Nâng cao): Chỉ gửi ack sau khi ghi xong
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                // Yêu cầu 10 (Nâng cao): JSON sai cú pháp -> bắt lỗi và từ chối thông điệp với requeue=false
                _logger.LogError(ex, "JSON sai cú pháp, từ chối thông điệp với requeue=false (DeliveryTag={DeliveryTag}).", ea.DeliveryTag);
                await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi xử lý thông điệp (DeliveryTag={DeliveryTag}), từ chối với requeue=false.", ea.DeliveryTag);
                await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: stoppingToken);
            }
        };

        // Yêu cầu 10 (Nâng cao): Tắt auto-ack (autoAck: false)
        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation("Worker đã sẵn sàng và đang lắng nghe trên hàng đợi '{Queue}'.", QueueName);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
