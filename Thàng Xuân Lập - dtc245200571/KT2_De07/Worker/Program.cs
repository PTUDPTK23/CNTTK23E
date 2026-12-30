using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "library.transfers";

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "guest",
    Password = "guest"
};

IConnection? connection = null;
IChannel? channel = null;

try
{
    connection = await factory.CreateConnectionAsync();
    channel = await connection.CreateChannelAsync();
    await channel.QueueDeclareAsync(
        queue: queueName,
        durable: false,
        exclusive: false,
        autoDelete: false,
        arguments: null);
    await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

    var consumer = new AsyncEventingBasicConsumer(channel);
    consumer.ReceivedAsync += async (_, eventArgs) =>
    {
        try
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
            var message = JsonSerializer.Deserialize<TransferMessage>(json)
                ?? throw new JsonException("Transfer message is null.");

            Console.WriteLine("[BOOK TRANSFER]");
            Console.WriteLine($"Ticket ID: {message.TicketId}");
            Console.WriteLine($"Book Code: {message.BookCode}");
            Console.WriteLine($"Quantity: {message.Quantity}");

            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"Invalid JSON, message rejected: {ex.Message}");
            await channel.BasicNackAsync(
                eventArgs.DeliveryTag,
                multiple: false,
                requeue: false);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Message processing failed: {ex.Message}");
            await channel.BasicNackAsync(
                eventArgs.DeliveryTag,
                multiple: false,
                requeue: false);
        }
    };

    await channel.BasicConsumeAsync(
        queue: queueName,
        autoAck: false,
        consumer: consumer);

    Console.WriteLine($"Worker listening on queue {queueName}.");
    Console.WriteLine("Press Enter to stop.");
    Console.ReadLine();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Worker could not start: {ex.Message}");
    Environment.ExitCode = 1;
}
finally
{
    if (channel is not null)
    {
        await channel.CloseAsync();
    }

    if (connection is not null)
    {
        await connection.CloseAsync();
    }
}

sealed class TransferMessage
{
    [JsonPropertyName("ticketId")]
    public string TicketId { get; init; } = string.Empty;

    [JsonPropertyName("bookCode")]
    public string BookCode { get; init; } = string.Empty;

    [JsonPropertyName("quantity")]
    public int Quantity { get; init; }
}
