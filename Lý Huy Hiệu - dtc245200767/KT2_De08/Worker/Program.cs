using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<MaterialWorker>();

using var host = builder.Build();
await host.RunAsync();

// Dữ liệu phiếu cấp vật tư giải mã từ JSON
public sealed record MaterialTicket(
    string TicketId,
    string ItemCode,
    int Quantity
);

// Worker độc lập tiêu thụ thông điệp từ RabbitMQ (API bất đồng bộ RabbitMQ.Client v7)
public sealed class MaterialWorker : BackgroundService
{
    private const string QueueName = "workshop.materials";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            Port = 5672
        };

        // 1. Kết nối RabbitMQ trên localhost (có thể khởi động trước gRPC Server)
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // 2. Tự khai báo queue workshop.materials đồng bộ tham số với Server
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // Nhận từng thông điệp một để kiểm soát ack thủ công rõ ràng
        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        // 3. Đăng ký AsyncEventingBasicConsumer với autoAck: false
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var rawJson = Encoding.UTF8.GetString(ea.Body.ToArray());

            try
            {
                var ticket = JsonSerializer.Deserialize<MaterialTicket>(rawJson, JsonOptions);

                // Từ chối nếu payload null hoặc thiếu trường bắt buộc / số lượng không hợp lệ
                if (ticket is null
                    || string.IsNullOrWhiteSpace(ticket.TicketId)
                    || string.IsNullOrWhiteSpace(ticket.ItemCode)
                    || ticket.Quantity < 1)
                {
                    Console.WriteLine($"[CẢNH BÁO] Từ chối thông điệp thiếu dữ liệu hoặc không hợp lệ: {rawJson}");
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                    return;
                }

                // 4. Ghi đúng một dòng ra console cho mỗi phiếu hợp lệ
                Console.WriteLine($"[PHIẾU] Mã phiếu: {ticket.TicketId} | Mã mặt hàng: {ticket.ItemCode} | Số lượng: {ticket.Quantity}");

                // 5. Chỉ gửi ack sau khi đã ghi xong ra console
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (JsonException ex)
            {
                // Bắt lỗi JSON sai cú pháp và từ chối (requeue = false) để không kẹt hàng đợi
                Console.WriteLine($"[LỖI JSON] Từ chối thông điệp sai cú pháp ({ex.Message}): {rawJson}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LỖI XỬ LÝ] Từ chối thông điệp do lỗi không mong muốn ({ex.Message}): {rawJson}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}' trên localhost:5672 (nhấn Ctrl+C để dừng)...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Dừng worker bình thường khi nhận tín hiệu hủy
        }
    }
}
