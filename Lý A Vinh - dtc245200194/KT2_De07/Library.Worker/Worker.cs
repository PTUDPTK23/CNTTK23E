using System.Text.Json;
using Library.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Library.Worker;

public sealed class Worker : BackgroundService
{
    private const string QueueName = "library.transfers";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            UserName = "guest",
            Password = "guest"
        };

        // Worker tự kết nối và tự khai báo queue, nên có thể chạy trước gRPC server.
        await using var connection =
            await factory.CreateConnectionAsync(stoppingToken);

        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                // Giải mã JSON.
                byte[] body = eventArgs.Body.ToArray();
                var transfer = JsonSerializer.Deserialize<TransferMessage>(body);

                if (transfer is null)
                {
                    throw new JsonException("JSON không tạo được đối tượng phiếu điều chuyển.");
                }

                // Yêu cầu 8: ghi đủ 3 thông tin ra console.
                Console.WriteLine(
                    $"Mã phiếu: {transfer.TransferId} | " +
                    $"Mã đầu sách: {transfer.BookCode} | " +
                    $"Số bản sách: {transfer.Quantity}");

                // Yêu cầu 10: chỉ ACK sau khi xử lý/ghi console xong.
                await channel.BasicAckAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"JSON không hợp lệ, loại bỏ message: {ex.Message}");

                // JSON sai cú pháp: NACK, không đưa lại queue.
                await channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Lỗi xử lý message: {ex.Message}");

                // Lỗi xử lý khác JSON: đưa lại queue để có thể xử lý lại.
                await channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker đang lắng nghe queue '{QueueName}'...");
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
