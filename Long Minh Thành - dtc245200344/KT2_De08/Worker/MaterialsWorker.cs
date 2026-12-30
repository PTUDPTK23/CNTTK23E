using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Worker;

public class MaterialsWorker : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            UserName = "guest",
            Password = "guest"
        };

        await using var connection =
            await factory.CreateConnectionAsync(stoppingToken);

        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: "workshop.materials",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (sender, ea) =>
        {
            string json = Encoding.UTF8.GetString(
                ea.Body.ToArray());

            var message =
                JsonSerializer.Deserialize<MaterialMessage>(json);

            if (message != null)
            {
                Console.WriteLine("\n===== PHIEU CAP VAT TU =====");
                Console.WriteLine($"Ma phieu: {message.TicketCode}");
                Console.WriteLine($"Ma mat hang: {message.ItemCode}");
                Console.WriteLine($"So luong: {message.Quantity}");
                Console.WriteLine("============================");
            }

            await channel.BasicAckAsync(
                ea.DeliveryTag, false);
        };

        await channel.BasicConsumeAsync(
            queue: "workshop.materials",
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine("Worker dang lang nghe RabbitMQ...");

        try
        {
            await Task.Delay(
                Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Worker dang dung...");
        }
    }
}

public class MaterialMessage
{
    [JsonPropertyName("ticket_code")]
    public string TicketCode { get; set; } = "";

    [JsonPropertyName("item_code")]
    public string ItemCode { get; set; } = "";

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }
}
