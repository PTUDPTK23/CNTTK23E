using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

const string queueName = "workshop.materials";
var hostName = args.Length >= 1 ? args[0] : "localhost";

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
};

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Khai bao queue o ca worker de co the khoi dong truoc gRPC server
await channel.QueueDeclareAsync(
    queue: queueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (sender, ea) =>
{
    try
    {
        var raw = Encoding.UTF8.GetString(ea.Body.ToArray());
        var ticket = JsonSerializer.Deserialize<MaterialTicket>(raw, jsonOptions);

        if (ticket is null
            || string.IsNullOrWhiteSpace(ticket.TicketCode)
            || string.IsNullOrWhiteSpace(ticket.ItemCode)
            || ticket.Quantity < 1)
        {
            throw new JsonException("Dữ liệu phiếu thiếu trường bắt buộc hoặc số lượng không hợp lệ.");
        }

        Console.WriteLine($"Phiếu: {ticket.TicketCode} | Mặt hàng: {ticket.ItemCode} | Số lượng: {ticket.Quantity}");

        // Chi gui ack sau khi da ghi thong tin phieu ra console
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[LỖI JSON] Từ chối thông điệp #{ea.DeliveryTag}: {ex.Message}");
        await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[LỖI] Từ chối thông điệp #{ea.DeliveryTag}: {ex.Message}");
        await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker đang lắng nghe hàng đợi '{queueName}' trên {hostName}. Nhấn Ctrl+C để dừng...");

var exit = new TaskCompletionSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    exit.TrySetResult();
};

await exit.Task;

record MaterialTicket(string TicketCode, string ItemCode, int Quantity);
