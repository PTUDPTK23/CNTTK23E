using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

public class MaterialWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await MaterialTicket.CreateFactory().CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(MaterialTicket.QueueName, durable: true,
            exclusive: false, autoDelete: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, message) =>
        {
            try
            {
                var ticket = JsonSerializer.Deserialize<MaterialTicket>(message.Body.Span);
                if (ticket == null || string.IsNullOrWhiteSpace(ticket.TicketId) ||
                    string.IsNullOrWhiteSpace(ticket.ItemCode) || ticket.Quantity < 1)
                    throw new JsonException("Phiếu thiếu dữ liệu hoặc số lượng không hợp lệ.");

                Console.WriteLine($"Phiếu {ticket.TicketId} | Mặt hàng {ticket.ItemCode} | Số lượng {ticket.Quantity}");
                await channel.BasicAckAsync(message.DeliveryTag, multiple: false);
            }
            catch (JsonException)
            {
                Console.WriteLine("Từ chối phiếu JSON không hợp lệ.");
                await channel.BasicRejectAsync(message.DeliveryTag, requeue: false);
            }
        };

        await channel.BasicConsumeAsync(MaterialTicket.QueueName, autoAck: false,
            consumer: consumer, cancellationToken: stoppingToken);
        Console.WriteLine($"Đang chờ phiếu trên {MaterialTicket.QueueName}");
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
