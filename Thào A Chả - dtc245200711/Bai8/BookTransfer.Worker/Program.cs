using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

const string QueueName = "library.transfers";
var hostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";

var factory = new ConnectionFactory { HostName = hostName };

Console.WriteLine($"Đang kết nối tới RabbitMQ tại '{hostName}'...");
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Yêu cầu 7: Khai báo hàng đợi để worker có thể khởi động trước dịch vụ gRPC
await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
};

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var body = ea.Body.ToArray();
    var json = Encoding.UTF8.GetString(body);

    try
    {
        // Yêu cầu 8: Giải mã nội dung JSON
        var message = JsonSerializer.Deserialize<BookTransferMessage>(json, jsonOptions);
        if (message is null ||
            string.IsNullOrWhiteSpace(message.TicketId) ||
            string.IsNullOrWhiteSpace(message.BookCode) ||
            message.Quantity < 1)
        {
            Console.Error.WriteLine($"[TỪ CHỐI] Dữ liệu phiếu không hợp lệ (requeue=false): {json}");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        // Yêu cầu 8: Ghi một dòng ra console gồm mã phiếu, mã đầu sách và số bản sách
        Console.WriteLine($"Phiếu {message.TicketId} | Mã đầu sách: {message.BookCode} | Số bản sách: {message.Quantity}");

        // Yêu cầu 10: Chỉ gửi ack sau khi ghi xong
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        // Yêu cầu 10: Với JSON sai cú pháp, bắt lỗi và từ chối với requeue=false
        Console.Error.WriteLine($"[LỖI JSON] Sai cú pháp JSON ({ex.Message}). Từ chối thông điệp (requeue=false).");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[LỖI] Không thể xử lý thông điệp ({ex.Message}). Từ chối thông điệp (requeue=false).");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
};

// Yêu cầu 10: Tắt auto-ack
await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker đã sẵn sàng và đang lắng nghe hàng đợi '{QueueName}'. Nhấn Ctrl+C để dừng.");

var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

try
{
    await Task.Delay(Timeout.Infinite, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Worker đang dừng...");
}

internal sealed record BookTransferMessage(string TicketId, string BookCode, int Quantity);
