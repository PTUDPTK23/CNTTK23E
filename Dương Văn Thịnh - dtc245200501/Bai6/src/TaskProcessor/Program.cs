using System.Text;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var host = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = host };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync("edusubmit.tasks", durable: true, exclusive: false, autoDelete: false);
await channel.BasicQosAsync(0, 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    try
    {
        var task = Encoding.UTF8.GetString(delivery.Body.Span);
        Console.WriteLine($"Processing: {task}");
        await Task.Delay(500);
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"Task failed: {exception.Message}; requeueing.");
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true);
    }
};

await channel.BasicConsumeAsync("edusubmit.tasks", autoAck: false, consumer);
Console.WriteLine("TaskProcessor is listening on edusubmit.tasks. Press Ctrl+C to stop.");
await Task.Delay(Timeout.Infinite);
