// Sinh viên: Nguyễn Doãn Thành Long - MSSV: dtc245200327 - Mã đề 08
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

public class MaterialsWorker : BackgroundService
{
    private const string QueueName = "workshop.materials";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // Worker tự khai báo hàng đợi (cùng tham số với dịch vụ) nên chạy trước dịch vụ gRPC được
        await channel.QueueDeclareAsync(
            queue: QueueName, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var ticket = JsonSerializer.Deserialize<MaterialTicket>(ea.Body.Span)
                    ?? throw new JsonException("Nội dung phiếu là null.");
                Console.WriteLine(
                    $"Phiếu {ticket.TicketId} | Mặt hàng: {ticket.ItemCode} | Số lượng: {ticket.Quantity}");
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"Từ chối thông điệp JSON sai: {ex.Message}");
                await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
                return;
            }

            // Chỉ ack sau khi đã ghi xong
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        };

        await channel.BasicConsumeAsync(
            queue: QueueName, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
        Console.WriteLine($"Worker đang chờ phiếu trên {QueueName}...");

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

public record MaterialTicket(string TicketId, string ItemCode, int Quantity);
