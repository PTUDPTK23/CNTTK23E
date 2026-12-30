using System.Text.Json;
using LibraryTransfers;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

public class TransferWorker : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = "localhost"
        };

        await using var connection =
            await factory.CreateConnectionAsync(stoppingToken);

        await using var channel =
            await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: "library.transfers",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (sender, ea) =>
        {
            try
            {
                // Cau 8: Giai ma JSON
                var ticket =
                    JsonSerializer.Deserialize<TransferTicket>(
                        ea.Body.Span);

                if (ticket == null ||
                    string.IsNullOrWhiteSpace(ticket.TicketId) ||
                    string.IsNullOrWhiteSpace(ticket.BookId) ||
                    ticket.Quantity < 1)
                {
                    throw new JsonException();
                }

                // In thong tin phieu
                Console.WriteLine(
                    $"Ma phieu: {ticket.TicketId} | " +
                    $"Ma dau sach: {ticket.BookId} | " +
                    $"So ban sach: {ticket.Quantity}");

                // Cau 10: Xac nhan sau khi ghi xong
                await channel.BasicAckAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false);
            }
            catch (JsonException)
            {
                Console.WriteLine("JSON khong hop le");

                // Tu choi thong diep loi
                await channel.BasicRejectAsync(
                    deliveryTag: ea.DeliveryTag,
                    requeue: false);
            }
        };

        // Cau 10: Tat auto-ack
        await channel.BasicConsumeAsync(
            queue: "library.transfers",
            autoAck: false,
            consumer: consumer);

        Console.WriteLine("Worker dang cho thong diep...");

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}