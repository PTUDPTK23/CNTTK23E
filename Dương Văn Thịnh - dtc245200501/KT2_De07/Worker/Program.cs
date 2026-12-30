using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<TransferConsumer>();
using var host = builder.Build();
await host.RunAsync();

internal sealed class TransferConsumer : BackgroundService
{
    private const string QueueName = "library.transfers";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new RabbitMQ.Client.ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: false,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new RabbitMQ.Client.Events.AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            TransferMessage? message;
            try
            {
                message = System.Text.Json.JsonSerializer.Deserialize<TransferMessage>(
                    delivery.Body.Span);
            }
            catch (System.Text.Json.JsonException exception)
            {
                Console.Error.WriteLine($"JSON phiếu không hợp lệ: {exception.Message}");
                await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false);
                return;
            }

            if (message is null)
            {
                Console.Error.WriteLine("Nội dung phiếu JSON rỗng hoặc không hợp lệ.");
                await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false);
                return;
            }

            Console.WriteLine(
                $"Phiếu {message.TicketId}: đầu sách {message.BookId}, số bản {message.CopyCount}");
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumerTag: string.Empty,
            noLocal: false,
            exclusive: false,
            arguments: null,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private sealed record TransferMessage(string TicketId, string BookId, int CopyCount);
}
