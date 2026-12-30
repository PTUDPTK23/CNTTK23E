using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;

var builder = Host.CreateApplicationBuilder(args);

var factory = new ConnectionFactory
{
    HostName = "127.0.0.1"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: "workshop.materials",
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(0, 1, false);

var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (sender, eventArgs) =>
{
    try
    {
        string message = Encoding.UTF8.GetString(
            eventArgs.Body.ToArray());

        using JsonDocument document = JsonDocument.Parse(message);

        Console.WriteLine("Da nhan phieu cap vat tu:");
        Console.WriteLine(message);

        await channel.BasicAckAsync(
            eventArgs.DeliveryTag, false);
    }
    catch (Exception ex)
    {
        Console.WriteLine("Loi xu ly: " + ex.Message);

        await channel.BasicNackAsync(
            eventArgs.DeliveryTag, false, false);
    }
};

await channel.BasicConsumeAsync(
    queue: "workshop.materials",
    autoAck: false,
    consumer: consumer);

Console.WriteLine("Worker dang cho nhan phieu...");

using var host = builder.Build();

await host.RunAsync();