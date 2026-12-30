using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text.Json;

public class TransferWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        await using var connection = await TransferTicket.Factory().CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(TransferTicket.Queue, durable: true, exclusive: false, autoDelete: false);
        await channel.BasicQosAsync(0, 1, false);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                var ticket = JsonSerializer.Deserialize<TransferTicket>(delivery.Body.Span);
                if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketId) ||
                    string.IsNullOrWhiteSpace(ticket.BookCode) || ticket.Copies < 1)
                    throw new JsonException("Thiếu dữ liệu phiếu.");
                Console.WriteLine($"Phiếu {ticket.TicketId.ReplaceLineEndings(" ")} | Mã đầu sách {ticket.BookCode.ReplaceLineEndings(" ")} | {ticket.Copies} bản");
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine($"Từ chối JSON lỗi: {ex.Message}");
                await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false);
            }
        };
        await channel.BasicConsumeAsync(TransferTicket.Queue, autoAck: false, consumer: consumer);
        Console.WriteLine($"Đang nghe {TransferTicket.Queue}");
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
