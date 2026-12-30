using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync("library.transfers", durable: false,
    exclusive: false, autoDelete: false, arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);
var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
consumer.ReceivedAsync += async (_, args) =>
{
    TransferMessage message;
    try
    {
        message = JsonSerializer.Deserialize<TransferMessage>(args.Body.Span, jsonOptions)
            ?? throw new JsonException("Phiếu rỗng.");
        if (string.IsNullOrWhiteSpace(message.Ticket) ||
            string.IsNullOrWhiteSpace(message.BookCode) || message.Count < 1)
            throw new JsonException("Phiếu thiếu dữ liệu hợp lệ.");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Không đọc được phiếu: {ex.Message}");
        await channel.BasicRejectAsync(args.DeliveryTag, requeue: false);
        return;
    }

    Console.WriteLine($"Mã phiếu: {message.Ticket}, mã đầu sách: {message.BookCode}, số lượng: {message.Count}");
    await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync("library.transfers", autoAck: false, consumer: consumer);
Console.WriteLine("Worker đang chờ phiếu trên queue library.transfers. Nhấn Ctrl+C để dừng.");

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cancellation.Token);
}
catch (OperationCanceledException)
{
    // Ctrl+C: giải phóng channel và connection qua await using.
}

public sealed record TransferMessage(string Ticket, string BookCode, int Count);
