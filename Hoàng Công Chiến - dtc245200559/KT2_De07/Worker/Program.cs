using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "library.transfers";
var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost",
    UserName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "library",
    Password = Environment.GetEnvironmentVariable("RABBITMQ_PASSWORD") ?? "library-dev"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(
    queue: queueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    try
    {
        var json = System.Text.Encoding.UTF8.GetString(eventArgs.Body.Span);
        var receipt = JsonSerializer.Deserialize<TransferReceipt>(json, JsonDefaults.Web);
        if (receipt is null || string.IsNullOrWhiteSpace(receipt.ReceiptId) ||
            string.IsNullOrWhiteSpace(receipt.BookId) || receipt.BookCount < 1)
        {
            throw new JsonException("Phiếu điều chuyển thiếu dữ liệu hợp lệ.");
        }

        Console.WriteLine(
            $"Phiếu: {receipt.ReceiptId} | Mã sách: {receipt.BookId} | Số lượng: {receipt.BookCount}");
        await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
    }
    catch (JsonException exception)
    {
        Console.Error.WriteLine($"Từ chối phiếu JSON không hợp lệ: {exception.Message}");
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(queue: queueName, autoAck: false, consumer: consumer);
Console.WriteLine($"Worker đang nghe queue '{queueName}'. Nhấn Ctrl+C để dừng.");
await Task.Delay(Timeout.InfiniteTimeSpan);

public sealed record TransferReceipt(string ReceiptId, string BookId, int BookCount);

static class JsonDefaults
{
    public static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
}
