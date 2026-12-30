using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "workshop.materials";

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Yêu cầu 7: Tự khai báo hàng đợi để Worker có thể khởi động trước Server
await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

Console.WriteLine($"[*] Worker dang lang nghe hang doi '{QueueName}'. Nhan Enter de thoat.");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (model, ea) =>
{
    var body = ea.Body.ToArray();
    var message = Encoding.UTF8.GetString(body);

    try
    {
        var ticket = JsonSerializer.Deserialize<MaterialTicket>(message);
        if (ticket == null || string.IsNullOrWhiteSpace(ticket.TicketId))
        {
            throw new JsonException("Du lieu phieu khong hop le.");
        }

        // Yêu cầu 8: Ghi một dòng ra console gồm mã phiếu, mã mặt hàng và số lượng
        Console.WriteLine($"[Da nhan phieu] Ma phieu: {ticket.TicketId} | Ma mat hang: {ticket.ItemCode} | So luong: {ticket.Quantity}");

        // Yêu cầu 10: Chỉ gửi ack sau khi ghi xong
        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[Loi JSON] Bo qua thong diep sai cu phap: {ex.Message}");
        // Yêu cầu 10: Từ chối thông điệp với requeue = false
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Loi xu ly] {ex.Message}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

// Yêu cầu 10: Tắt autoAck
await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.ReadLine();

public class MaterialTicket
{
    public string TicketId { get; set; } = string.Empty;
    public string ItemCode { get; set; } = string.Empty;
    public int Quantity { get; set; }
}