
using RabbitMQ.Client;
using Messaging.Contracts;
using System.Text;
using System.Text.Json;

// 1. Lấy địa chỉ RabbitMQ
var hostName =
    Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";

// 2. Tạo kết nối
var factory = new ConnectionFactory
{
    HostName = hostName
};

await using var connection =
    await factory.CreateConnectionAsync("MessageSender");

// 3. Tạo Channel
await using var channel =
    await connection.CreateChannelAsync();

// 4. Khai báo Queue
await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// 5. Lấy số lượng công việc từ dòng lệnh
int count = args.Length > 0
    ? int.Parse(args[0])
    : 5;

string taskName = "Cham bai";

// 6. Gửi thông điệp
for (int i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{taskName} {i}",
        Priority: 1,
        CreatedAt: DateTimeOffset.UtcNow);

    // Chuyển đối tượng thành JSON rồi thành byte
    var body = Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(message));

    // Thiết lập thuộc tính thông điệp
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = message.TaskId,
        Persistent = true
    };

    // Gửi thông điệp vào RabbitMQ
    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine(
        $"Da gui {message.TaskId}: {message.TaskName} ({body.Length} byte)");
}

Console.WriteLine(
    $"Xong. Da dua {count} cong viec vao '{QueueNames.TaskQueue}' tai {hostName}.");
