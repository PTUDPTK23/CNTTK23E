using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";             // Mã nguồn 6.7

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("MessageSender");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

if (args.Length > 0 && args[0].Equals("hong", StringComparison.OrdinalIgnoreCase))
{
    const string invalidJson = "{ day-khong-phai-json";
    var badBody = Encoding.UTF8.GetBytes(invalidJson);
    var badProps = new BasicProperties
    {
        ContentType = "application/json",
        Persistent = true
    };
    await channel.BasicPublishAsync(exchange: string.Empty,
        routingKey: QueueNames.TaskQueue, mandatory: false,
        basicProperties: badProps, body: badBody);

    Console.WriteLine($"[{DateTimeOffset.Now:HH:mm:ss.fff}] Da gui thong diep hong: {invalidJson}");
    return;
}

var count = 5;
var taskName = "Cham bai";
if (args.Length > 0)
{
    if (int.TryParse(args[0], out var parsedCount))
    {
        count = parsedCount;
        if (args.Length > 1)
            taskName = args[1];
    }
    else
    {
        taskName = args[0];
        if (args.Length > 1 && int.TryParse(args[1], out var secondCount))
            count = secondCount;
    }
}

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}", TaskName: $"{taskName} {i}",
        Priority: 1, CreatedAt: DateTimeOffset.UtcNow);

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = message.TaskId,
        Persistent = true
    };
    await channel.BasicPublishAsync(exchange: string.Empty,
        routingKey: QueueNames.TaskQueue, mandatory: false,
        basicProperties: properties, body: body);

    Console.WriteLine($"[{DateTimeOffset.Now:HH:mm:ss.fff}] Da gui {message.TaskId}: {message.TaskName} ({body.Length} byte)");
}

Console.WriteLine($"Xong. Da dua {count} cong viec vao '{QueueNames.TaskQueue}' tai {hostName}. Khong cho ai xu ly!");
