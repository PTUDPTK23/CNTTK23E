using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

public sealed class BookTransferWorker : BackgroundService
{
    public const string QueueName = "library.transfers";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ILogger<BookTransferWorker> _logger;
    private readonly string _hostName;

    public BookTransferWorker(
        IConfiguration configuration,
        ILogger<BookTransferWorker> logger)
    {
        _logger = logger;
        _hostName = configuration["RabbitMQ:HostName"]
            ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
            ?? "localhost";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var payload = Encoding.UTF8.GetString(ea.Body.Span);

            try
            {
                var message = JsonSerializer.Deserialize<BookTransferMessage>(payload, JsonOptions);

                if (message is null
                    || string.IsNullOrWhiteSpace(message.TicketId)
                    || string.IsNullOrWhiteSpace(message.BookId)
                    || message.Quantity < 1)
                {
                    Console.Error.WriteLine(
                        $"[Worker] Thông điệp thiếu trường hoặc dữ liệu không hợp lệ (deliveryTag={ea.DeliveryTag}): {payload}. Từ chối với requeue=false.");
                    if (channel.IsOpen)
                    {
                        await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: CancellationToken.None);
                    }
                    return;
                }

                Console.WriteLine(
                    $"[Worker] Mã phiếu: {message.TicketId} | Mã đầu sách: {message.BookId} | Số bản sách: {message.Quantity}");

                if (channel.IsOpen)
                {
                    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: CancellationToken.None);
                }
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine(
                    $"[Worker] Lỗi JSON sai cú pháp (deliveryTag={ea.DeliveryTag}): {ex.Message}. Từ chối với requeue=false.");
                if (channel.IsOpen)
                {
                    await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(
                    $"[Worker] Lỗi xử lý thông điệp (deliveryTag={ea.DeliveryTag}): {ex.Message}. Từ chối với requeue=false.");
                if (channel.IsOpen)
                {
                    await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: CancellationToken.None);
                }
            }
        };

        var consumerTag = await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation("Worker đã kết nối RabbitMQ ({Host}) và đang lắng nghe hàng đợi {Queue}.", _hostName, QueueName);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Tắt worker một cách an toàn khi nhận tín hiệu dừng.
        }
        finally
        {
            if (channel.IsOpen)
            {
                await channel.BasicCancelAsync(consumerTag, noWait: false, cancellationToken: CancellationToken.None);
            }
        }
    }
}
