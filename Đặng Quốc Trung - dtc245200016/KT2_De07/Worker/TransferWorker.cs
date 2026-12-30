using System.Text.Json;
using LibraryTransfers;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

public sealed class TransferWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(
            cancellationToken: stoppingToken);
        await using var channel = await connection.CreateChannelAsync(
            cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: TransferMessage.QueueName, durable: true, exclusive: false,
            autoDelete: false, arguments: null, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            TransferMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<TransferMessage>(ea.Body.Span);
            }
            catch (JsonException)
            {
                Console.WriteLine("JSON khong hop le: NACK, requeue=false.");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            if (message is null || string.IsNullOrWhiteSpace(message.TransferId)
                || string.IsNullOrWhiteSpace(message.BookCode) || message.Copies < 1)
            {
                Console.WriteLine("Phieu khong hop le: NACK, requeue=false.");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            Console.WriteLine($"Ma phieu: {message.TransferId} | Ma dau sach: {message.BookCode} | So ban: {message.Copies}");
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        };

        await channel.BasicConsumeAsync(
            queue: TransferMessage.QueueName, autoAck: false, consumer: consumer,
            cancellationToken: stoppingToken);
        Console.WriteLine($"Worker dang cho phieu tren {TransferMessage.QueueName}.");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
