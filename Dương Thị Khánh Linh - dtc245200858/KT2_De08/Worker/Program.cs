using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "workshop.materials";

try
{
    var factory = new ConnectionFactory { HostName = "localhost" };
    await using var connection = await factory.CreateConnectionAsync();
    await using var channel = await connection.CreateChannelAsync();

    await channel.QueueDeclareAsync(queueName, durable: false, exclusive: false, autoDelete: false);

    var consumer = new AsyncEventingBasicConsumer(channel);
    consumer.ReceivedAsync += async (_, eventArgs) =>
    {
        try
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
            var ticket = JsonSerializer.Deserialize<MaterialIssueMessage>(json);
            if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketCode) ||
                string.IsNullOrWhiteSpace(ticket.ItemCode) || ticket.Quantity < 1)
            {
                Console.Error.WriteLine("Bỏ qua phiếu có dữ liệu không hợp lệ.");
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            Console.WriteLine($"Mã phiếu: {ticket.TicketCode}, Mã mặt hàng: {ticket.ItemCode}, Số lượng: {ticket.Quantity}");
            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
        }
        catch (JsonException exception)
        {
            Console.Error.WriteLine($"Không đọc được JSON của phiếu: {exception.Message}");
            await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        }
    };

    await channel.BasicConsumeAsync(queueName, autoAck: false, consumer);
    Console.WriteLine($"Worker đang chờ phiếu trên queue '{queueName}'. Nhấn Ctrl+C để dừng.");
    await Task.Delay(Timeout.InfiniteTimeSpan);
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Không thể kết nối hoặc chạy RabbitMQ worker: {exception.Message}");
}

internal sealed record MaterialIssueMessage(string TicketCode, string ItemCode, int Quantity);
