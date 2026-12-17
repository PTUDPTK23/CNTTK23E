using System.Text.Json;
using RabbitMQ.Client;

public static class Producer
{
    private const string QueueName = "task_queue";

    public static async Task PublishAsync(int taskCount)
    {
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            UserName = "guest",
            Password = "guest",
            AutomaticRecoveryEnabled = true
        };

        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        for (var index = 1; index <= taskCount; index++)
        {
            var workItem = new WorkItem(
                Guid.NewGuid(),
                $"task-{index}",
                500 + (index % 3) * 500,
                DateTimeOffset.UtcNow);

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: QueueName,
                mandatory: false,
                basicProperties: properties,
                body: JsonSerializer.SerializeToUtf8Bytes(workItem));

            Console.WriteLine(
                $"[Producer] da gui {workItem.Name} ({workItem.DurationMs} ms) vao {QueueName}");
        }

        Console.WriteLine($"[Producer] da xep {taskCount} thong diep JSON.");
    }
}
