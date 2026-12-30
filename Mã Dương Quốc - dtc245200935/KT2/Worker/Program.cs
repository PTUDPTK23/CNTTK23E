using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string RabbitHost = "localhost";
const string IssueQueue = "issue";

Console.WriteLine("=== Issue Worker ===");
Console.WriteLine($"Đang kết nối RabbitMQ tại {RabbitHost}, queue: {IssueQueue}");

while (true)
{
    IConnection? connection = null;
    IChannel? channel = null;

    try
    {
        var factory = new ConnectionFactory
        {
            HostName = RabbitHost,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(2)
        };

        connection = await factory.CreateConnectionAsync();
        channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(IssueQueue, durable: true, exclusive: false, autoDelete: false);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            var json = Encoding.UTF8.GetString(delivery.Body.ToArray());

            try
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;

                var ticketId = root.TryGetProperty("ticketId", out var ticket) ? ticket.GetString() : null;
                var machineCode = root.TryGetProperty("machineCode", out var machine) ? machine.GetString() : null;
                var quantity = root.TryGetProperty("quantity", out var quantityElement) &&
                               quantityElement.TryGetInt32(out var value)
                    ? value
                    : 0;

                if (string.IsNullOrWhiteSpace(ticketId) ||
                    string.IsNullOrWhiteSpace(machineCode) ||
                    quantity < 1)
                {
                    throw new InvalidDataException("JSON thiếu ticketId, mã máy hoặc số lượng hợp lệ.");
                }

                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Đã nhận issue:");
                Console.WriteLine(json);
                Console.WriteLine($"[SUCCESS] Ticket {ticketId}: máy {machineCode}, số lượng {quantity}");

                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException)
            {
                Console.WriteLine($"[ERROR] JSON phiếu lỗi: {ex.Message}");
                Console.WriteLine(json);
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Xử lý phiếu thất bại: {ex.Message}");
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true);
            }
        };

        await channel.BasicConsumeAsync(IssueQueue, autoAck: false, consumer);

        Console.WriteLine("Worker đang chờ phiếu trên queue 'issue'. Nhấn Ctrl+C để dừng.");
        await Task.Delay(Timeout.InfiniteTimeSpan);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[RETRY] Không thể kết nối RabbitMQ: {ex.Message}");
        await Task.Delay(TimeSpan.FromSeconds(3));
    }
    finally
    {
        if (channel is not null) await channel.DisposeAsync();
        if (connection is not null) await connection.DisposeAsync();
    }
}
