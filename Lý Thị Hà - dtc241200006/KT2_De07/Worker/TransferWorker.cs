using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

public sealed class TransferWorker(IConfiguration configuration) : BackgroundService
{
    public const string QueueName = "library.transfers";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hostName = configuration["RabbitMQ:HostName"]
            ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
            ?? "localhost";

        var factory = new ConnectionFactory
        {
            HostName = hostName,
            ClientProvidedName = "LibraryTransfer.Worker",
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // Khai báo hàng đợi trước khi consume để worker có thể khởi động trước dịch vụ gRPC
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
            var rawJson = Encoding.UTF8.GetString(ea.Body.ToArray());

            TransferTicketMessage? ticket;
            try
            {
                ticket = JsonSerializer.Deserialize<TransferTicketMessage>(rawJson, JsonOptions);
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"[Worker] JSON sai cú pháp ({ex.Message}) -> từ chối thông điệp (requeue=false).");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            if (ticket is null
                || string.IsNullOrWhiteSpace(ticket.TicketId)
                || string.IsNullOrWhiteSpace(ticket.BookCode)
                || ticket.Copies < 1)
            {
                Console.WriteLine($"[Worker] Thông điệp phiếu không hợp lệ -> từ chối thông điệp (requeue=false): {rawJson}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            Console.WriteLine(
                $"[Worker] Xử lý phiếu | Mã phiếu: {ticket.TicketId} | Mã đầu sách: {ticket.BookCode} | Số bản: {ticket.Copies}");

            // Chỉ gửi ack sau khi đã ghi xong ra console
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"[Worker] Đã kết nối RabbitMQ ({hostName}) và đang lắng nghe hàng đợi '{QueueName}'. Nhấn Ctrl+C để dừng.");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Dừng bình thường khi nhận tín hiệu hủy
        }
    }
}
