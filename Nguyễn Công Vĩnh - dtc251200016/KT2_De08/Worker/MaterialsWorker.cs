using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

public class MaterialsWorker : BackgroundService
{
    private const string QueueName = "workshop.materials";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Câu 7: kết nối và lắng nghe hàng đợi
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(queue: QueueName, durable: true, exclusive: false, autoDelete: false);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (sender, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            try
            {
                // Câu 8: giải mã JSON, ghi một dòng
                var message = JsonSerializer.Deserialize<MaterialMessage>(json)
                    ?? throw new JsonException("Thông điệp rỗng");
                Console.WriteLine($"Phiếu {message.TicketId} | Mã hàng: {message.ItemCode} | Số lượng: {message.Quantity}");

                // Câu 10: ghi xong mới xác nhận
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (JsonException)
            {
                // Câu 10: phiếu hỏng thì từ chối, không trả lại hàng đợi
                Console.WriteLine($"Bỏ phiếu hỏng: {json}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            }
        };

        await channel.BasicConsumeAsync(queue: QueueName, autoAck: false, consumer: consumer);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

public record MaterialMessage(string TicketId, string ItemCode, int Quantity);