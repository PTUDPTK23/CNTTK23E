using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "library.transfers";

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Yêu cầu 7: Khai báo queue tại Worker để có thể khởi động trước gRPC Service
await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

Console.WriteLine($"[*] Worker đang lắng nghe hàng đợi '{QueueName}'. Nhấn Enter để thoát...");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (model, ea) =>
{
    string message = Encoding.UTF8.GetString(ea.Body.ToArray());
    try
    {
        // Yêu cầu 8: Giải mã JSON
        var data = JsonSerializer.Deserialize<TransferMessage>(message);
        if (data == null || string.IsNullOrWhiteSpace(data.TicketId))
        {
            throw new JsonException("Dữ liệu phiếu không hợp lệ hoặc thiếu TicketId.");
        }

        Console.WriteLine($"[PHIẾU] Mã phiếu: {data.TicketId} | Mã đầu sách: {data.BookCode} | Số bản: {data.Copies}");

        // Yêu cầu 10: Chỉ gửi Ack sau khi ghi xong
        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[LỖI JSON] Từ chối thông điệp ({ex.Message}): {message}");
        // Yêu cầu 10: Từ chối thông điệp sai cú pháp với requeue = false
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[LỖI] {ex.Message}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

// Yêu cầu 10: Tắt auto-ack (autoAck: false)
await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.ReadLine();

public class TransferMessage
{
    public string TicketId { get; set; } = string.Empty;
    public string BookCode { get; set; } = string.Empty;
    public int Copies { get; set; }
}