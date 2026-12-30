using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;

var builder = Host.CreateApplicationBuilder(args);

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
};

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
        string message = Encoding.UTF8.GetString(eventArgs.Body.ToArray());

        var slip = JsonSerializer.Deserialize<MaterialSlip>(message, jsonOptions);
        if (slip is null ||
            string.IsNullOrWhiteSpace(slip.SlipCode) ||
            string.IsNullOrWhiteSpace(slip.ItemCode))
        {
            throw new JsonException("Thieu thong tin phieu cap vat tu trong JSON.");
        }

        Console.WriteLine($"Phieu: {slip.SlipCode} | Mat hang: {slip.ItemCode} | So luong: {slip.Quantity}");

        await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine("Loi JSON sai cu phap: " + ex.Message);

        await channel.BasicNackAsync(
            eventArgs.DeliveryTag,
            multiple: false,
            requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine("Loi xu ly: " + ex.Message);

        await channel.BasicNackAsync(
            eventArgs.DeliveryTag,
            multiple: false,
            requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: "workshop.materials",
    autoAck: false,
    consumer: consumer);

Console.WriteLine("Worker dang cho nhan phieu...");

using var host = builder.Build();

await host.RunAsync();

record MaterialSlip(string SlipCode, string ItemCode, int Quantity);