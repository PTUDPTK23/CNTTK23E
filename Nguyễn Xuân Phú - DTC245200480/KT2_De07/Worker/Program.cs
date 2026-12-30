using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<TransferWorkerService>();

using var host = builder.Build();
host.Run();

public sealed record TransferMessage(string ReceiptId, string BookId, int Copies);

public sealed class TransferWorkerService : BackgroundService
{
    private const string QueueName = "library.transfers";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                var msg = JsonSerializer.Deserialize<TransferMessage>(json, JsonOptions);

                if (msg is null || string.IsNullOrWhiteSpace(msg.ReceiptId) || string.IsNullOrWhiteSpace(msg.BookId))
                {
                    throw new JsonException("Thieu truong bat buoc trong thong diep JSON.");
                }

                Console.WriteLine($"[Worker] Nhan phieu: {msg.ReceiptId} | Ma dau sach: {msg.BookId} | So ban: {msg.Copies}");
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"[Worker] JSON sai cu phap, tu choi thong diep (requeue=false): {ex.Message}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"[Worker] Dang lang nghe hang doi '{QueueName}'...");
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
