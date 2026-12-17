
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using Messaging.Contracts;

// 1. Doc cau hinh
var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";

// 2. Doc 3 doi so: so luong, ten cong viec, muc uu tien
int taskCount = args.Length > 0 && int.TryParse(args[0], out var count)
    ? count : 5;

string taskName = args.Length > 1 ? args[1] : "Xu ly cong viec";

int priority = args.Length > 2 && int.TryParse(args[2], out var p)
    ? p : 1;

// Kiem tra du lieu dau vao
if (taskCount <= 0)
{
    Console.WriteLine("So luong cong viec phai lon hon 0!");
    return;
}

if (priority < 1 || priority > 3)
{
    Console.WriteLine("Muc uu tien phai tu 1 den 3!");
    return;
}

// 3. Tao ket noi RabbitMQ
var factory = new ConnectionFactory
{
    HostName = hostName
};

await using var connection =
    await factory.CreateConnectionAsync("MessageSender");

Console.WriteLine("Da ket noi RabbitMQ thanh cong!");

// 4. Tao Channel
await using var channel =
    await connection.CreateChannelAsync();

// 5. Khai bao Queue
await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null
);

Console.WriteLine("Khai bao Queue thanh cong!");

// 6. Tao va gui Message
for (int i = 1; i <= taskCount; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{taskName} {i}",
        Priority: priority,
        CreatedAt: DateTimeOffset.UtcNow
    );

    var json = JsonSerializer.Serialize(message);
    var body = Encoding.UTF8.GetBytes(json);

    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = message.TaskId,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: properties,
        body: body
    );

    Console.WriteLine(
        $"Da gui: {message.TaskId} - {message.TaskName} (uu tien {message.Priority})"
    );
}

Console.WriteLine("--------------------------------");
Console.WriteLine($"Da gui thanh cong {taskCount} Message!");
Console.WriteLine($"Muc uu tien: {priority}");
Console.WriteLine($"Host: {hostName}");
Console.WriteLine($"Queue: {QueueNames.TaskQueue}");
Console.WriteLine("--------------------------------");
