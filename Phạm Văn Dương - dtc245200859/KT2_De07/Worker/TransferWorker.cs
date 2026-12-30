using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Library.Transfers;

internal sealed class TransferWorker(ConnectionFactory connectionFactory) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await connectionFactory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            TransferTicket.QueueName, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            TransferTicket? ticket;
            try
            {
                ticket = JsonSerializer.Deserialize<TransferTicket>(delivery.Body.Span);
            }
            catch (JsonException)
            {
                await channel.BasicRejectAsync(
                    delivery.DeliveryTag, requeue: false, cancellationToken: delivery.CancellationToken);
                return;
            }

            if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketCode)
                || string.IsNullOrWhiteSpace(ticket.BookCode) || ticket.CopyCount < 1)
            {
                await channel.BasicRejectAsync(
                    delivery.DeliveryTag, requeue: false, cancellationToken: delivery.CancellationToken);
                return;
            }

            var bookCode = ticket.BookCode.ReplaceLineEndings(" ");
            var ticketCode = ticket.TicketCode.ReplaceLineEndings(" ");
            await Console.Out.WriteLineAsync(
                $"Mã phiếu: {ticketCode} | Mã đầu sách: {bookCode} | Số bản sách: {ticket.CopyCount}");
            await channel.BasicAckAsync(
                delivery.DeliveryTag, multiple: false, cancellationToken: delivery.CancellationToken);
        };

        await channel.BasicConsumeAsync(
            TransferTicket.QueueName, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
