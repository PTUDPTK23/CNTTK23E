using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;
var factory = new ConnectionFactory
{
    HostName = "localhost"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Worker tự khai báo hàng đợi để có thể chạy trước Server.
await channel.QueueDeclareAsync(
    queue: "library.transfers",
    durable: false,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (sender, eventArgs) =>
{
    string json = Encoding.UTF8.GetString(eventArgs.Body.Span);

    try
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        string? transferId = root.GetProperty("TransferId").GetString();
        string? bookId = root.GetProperty("BookId").GetString();
        int quantity = root.GetProperty("Quantity").GetInt32();

        Console.WriteLine(
            $"Phiếu: {transferId} | Mã đầu sách: {bookId} | Số bản: {quantity}");
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"Từ chối phiếu do JSON sai cú pháp: {ex.Message}");

        await channel.BasicRejectAsync(
            deliveryTag: eventArgs.DeliveryTag,
            requeue: false);

        return;
    }

    await channel.BasicAckAsync(
        deliveryTag: eventArgs.DeliveryTag,
        multiple: false);
};

await channel.BasicConsumeAsync(
    queue: "library.transfers",
    autoAck: false,
    consumer: consumer);

Console.WriteLine("Worker đang chờ phiếu. Nhấn Enter để dừng.");
Console.ReadLine();