using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

const string QueueName = "library.transfers";

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
};

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync(options: null);

// Yêu cầu 7: Khai báo hàng đợi để worker có thể khởi động trước dịch vụ gRPC
await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (sender, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.Span);

    try
    {
        // Yêu cầu 8: Giải mã nội dung JSON
        var slip = JsonSerializer.Deserialize<TransferSlipMessage>(json, jsonOptions);

        if (slip is null ||
            string.IsNullOrWhiteSpace(slip.SlipId) ||
            string.IsNullOrWhiteSpace(slip.BookCode) ||
            slip.Quantity < 1)
        {
            Console.WriteLine($"[Lỗi dữ liệu] Phiếu không hợp lệ: {json}. Từ chối thông điệp (requeue=false).");
            await channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false);
            return;
        }

        // Ghi một dòng ra console cho mỗi phiếu gồm mã phiếu, mã đầu sách và số bản sách
        Console.WriteLine($"Mã phiếu: {slip.SlipId} | Mã đầu sách: {slip.BookCode} | Số bản sách: {slip.Quantity}");

        // Yêu cầu 10: Chỉ gửi ack sau khi ghi xong
        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        // Yêu cầu 10: Với JSON sai cú pháp, bắt lỗi và từ chối thông điệp với requeue=false
        Console.WriteLine($"[Lỗi JSON] Cú pháp không hợp lệ ({ex.Message}). Từ chối thông điệp (requeue=false).");
        await channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Lỗi xử lý] {ex.Message}. Từ chối thông điệp (requeue=false).");
        await channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false);
    }
};

// Yêu cầu 10: Tắt auto-ack (autoAck: false)
await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker đang lắng nghe trên hàng đợi '{QueueName}'. Nhấn Ctrl+C để thoát...");

using var cts = new CancellationTokenSource();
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

sealed class TransferSlipMessage
{
    public string? SlipId { get; set; }
    public string? BookCode { get; set; }
    public int Quantity { get; set; }
}
