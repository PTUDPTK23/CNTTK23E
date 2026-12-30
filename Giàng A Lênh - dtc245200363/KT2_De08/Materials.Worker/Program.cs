using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "workshop.materials";

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "guest",
    Password = "guest",
    DispatchConsumersAsync = false
};

using var connection = factory.CreateConnection();
using var channel = connection.CreateModel();

channel.QueueDeclare(
    queue: queueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new EventingBasicConsumer(channel);
consumer.Received += (_, eventArgs) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
        var ticket = JsonSerializer.Deserialize<MaterialTicket>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (ticket is null ||
            string.IsNullOrWhiteSpace(ticket.TicketId) ||
            string.IsNullOrWhiteSpace(ticket.ItemCode) ||
            ticket.Quantity < 1)
        {
            throw new JsonException("Thông tin phiếu không hợp lệ.");
        }

        Console.WriteLine(
            $"Đã xử lý phiếu: {ticket.TicketId} | Mặt hàng: {ticket.ItemCode} | Số lượng: {ticket.Quantity}");

        // Ack chỉ sau khi ghi console xong.
        channel.BasicAck(deliveryTag: eventArgs.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"JSON không hợp lệ, từ chối thông điệp: {ex.Message}");
        // Không requeue để worker tiếp tục nhận thông điệp kế tiếp.
        channel.BasicNack(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false,
            requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Lỗi xử lý thông điệp: {ex.Message}");
        // Lỗi không phải JSON: tránh ack nhầm; đưa lại hàng đợi để không mất phiếu.
        channel.BasicNack(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false,
            requeue: true);
    }
};

channel.BasicConsume(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker đang lắng nghe hàng đợi '{queueName}'. Nhấn Ctrl+C để dừng.");
await Task.Delay(Timeout.Infinite);

internal sealed class MaterialTicket
{
    public string TicketId { get; set; } = "";
    public string ItemCode { get; set; } = "";
    public int Quantity { get; set; }
}
