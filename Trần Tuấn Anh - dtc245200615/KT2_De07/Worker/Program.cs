using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "library.transfers";
var factory = new ConnectionFactory { HostName = "localhost" };
using var connection = factory.CreateConnection();
using var channel = connection.CreateModel();
channel.QueueDeclare(queueName, durable: true, exclusive: false, autoDelete: false, arguments: null);
if (args.Contains("--publish-invalid", StringComparer.OrdinalIgnoreCase))
{
    channel.BasicPublish("", queueName, basicProperties: null,
        body: Encoding.UTF8.GetBytes("{ this is not valid JSON"));
    Console.WriteLine("Đã đưa một thông điệp JSON lỗi vào hàng đợi.");
    return;
}
channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new EventingBasicConsumer(channel);
consumer.Received += (_, eventArgs) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
        var ticket = JsonSerializer.Deserialize<TransferTicket>(json);
        if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketId) ||
            string.IsNullOrWhiteSpace(ticket.BookId) || ticket.CopyCount < 1)
            throw new JsonException("Phiếu thiếu trường bắt buộc hoặc có giá trị không hợp lệ.");

        Console.WriteLine($"Đã xử lý phiếu {ticket.TicketId}: đầu sách {ticket.BookId}, số bản {ticket.CopyCount}.");
        channel.BasicAck(eventArgs.DeliveryTag, multiple: false);
    }
    catch (Exception ex) when (ex is JsonException or NotSupportedException or FormatException)
    {
        Console.Error.WriteLine($"JSON phiếu không hợp lệ, loại bỏ: {ex.Message}");
        channel.BasicNack(eventArgs.DeliveryTag, multiple: false, requeue: false);
    }
};

channel.BasicConsume(queue: queueName, autoAck: false, consumer: consumer);
Console.WriteLine($"Worker đang nghe hàng đợi '{queueName}'. Nhấn Ctrl+C để dừng.");
await Task.Delay(Timeout.Infinite);

public sealed record TransferTicket(string TicketId, string BookId, int CopyCount);
