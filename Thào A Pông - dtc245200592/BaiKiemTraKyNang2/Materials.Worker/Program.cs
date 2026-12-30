using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "workshop.materials";

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "printuser",
    Password = "printpass123"
};

Console.WriteLine("===== MATERIALS WORKER =====");
Console.WriteLine("Dang ket noi RabbitMQ...");

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: false,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);

// Câu 10: autoAck=false. Chỉ ACK sau khi giải mã, kiểm tra và ghi console xong.
// JSON lỗi: NACK requeue=false để bỏ thông điệp lỗi và tiếp tục nhận phiếu sau.
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    try
    {
        var message = JsonSerializer.Deserialize<MaterialMessage>(eventArgs.Body.Span);

        if (message is null ||
            string.IsNullOrWhiteSpace(message.MaterialSlipId) ||
            string.IsNullOrWhiteSpace(message.ItemCode) ||
            message.Quantity < 1)
        {
            throw new JsonException("Thong diep JSON khong hop le.");
        }

        Console.WriteLine(
            $"Da xu ly phieu: MaPhieu={message.MaterialSlipId}, " +
            $"MaMatHang={message.ItemCode}, SoLuong={message.Quantity}");

        await channel.BasicAckAsync(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"JSON LOI, tu choi thong diep: {ex.Message}");

        await channel.BasicNackAsync(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false,
            requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker dang lang nghe queue '{queueName}'. Nhan Enter de dung.");
Console.ReadLine();

public sealed class MaterialMessage
{
    public string MaterialSlipId { get; set; } = "";
    public string ItemCode { get; set; } = "";
    public int Quantity { get; set; }
}
