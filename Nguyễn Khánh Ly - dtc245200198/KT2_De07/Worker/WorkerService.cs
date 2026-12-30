using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

/// <summary>
/// BackgroundService độc lập kết nối RabbitMQ và xử lý liên tục các phiếu điều chuyển sách từ queue library.transfers.
/// </summary>
public sealed class WorkerService : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly RabbitMqOptions _options;
    private readonly ILogger<WorkerService> _logger;

    public WorkerService(IOptions<RabbitMqOptions> options, ILogger<WorkerService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            Port = _options.Port,
            UserName = _options.UserName,
            Password = _options.Password
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                await channel.QueueDeclareAsync(
                    queue: _options.QueueName,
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

                var channelClosedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                connection.ConnectionShutdownAsync += (_, args) =>
                {
                    if (!stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogWarning("Kết nối RabbitMQ bị đóng: {ReplyText}. Đang chuẩn bị kết nối lại...", args.ReplyText);
                    }
                    channelClosedTcs.TrySetResult();
                    return Task.CompletedTask;
                };

                channel.ChannelShutdownAsync += (_, args) =>
                {
                    if (!stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogWarning("Kênh RabbitMQ bị đóng: {ReplyText}. Đang chuẩn bị mở lại...", args.ReplyText);
                    }
                    channelClosedTcs.TrySetResult();
                    return Task.CompletedTask;
                };

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    await ProcessDeliveryAsync(channel, ea, stoppingToken);
                };

                await channel.BasicConsumeAsync(
                    queue: _options.QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                Console.WriteLine(
                    $"[WORKER] Đã kết nối RabbitMQ ({_options.HostName}:{_options.Port}) và đang lắng nghe queue '{_options.QueueName}' (autoAck=false)...");

                await channelClosedTcs.Task.WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể kết nối hoặc duy trì phiên lắng nghe RabbitMQ tại {HostName}:{Port}. Thử lại sau 3 giây...",
                    _options.HostName,
                    _options.Port);

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }

        Console.WriteLine("[WORKER] Đã dừng lắng nghe RabbitMQ.");
    }

    private async Task ProcessDeliveryAsync(
        IChannel channel,
        BasicDeliverEventArgs ea,
        CancellationToken stoppingToken)
    {
        try
        {
            var payload = Encoding.UTF8.GetString(ea.Body.Span);

            TransferMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<TransferMessage>(payload, JsonOptions);
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine(
                    $"[WORKER][NACK] JSON sai cú pháp (DeliveryTag={ea.DeliveryTag}): {ex.Message}. Payload='{payload}'");

                await channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            if (message is null
                || string.IsNullOrWhiteSpace(message.TicketId)
                || string.IsNullOrWhiteSpace(message.BookId)
                || message.Quantity < 1)
            {
                Console.Error.WriteLine(
                    $"[WORKER][NACK] Thông điệp thiếu trường hoặc dữ liệu không hợp lệ (DeliveryTag={ea.DeliveryTag}). Payload='{payload}'");

                await channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            Console.WriteLine(
                $"[TRANSFER] TicketId: {message.TicketId}, BookId: {message.BookId}, Quantity: {message.Quantity}");

            await channel.BasicAckAsync(
                deliveryTag: ea.DeliveryTag,
                multiple: false,
                cancellationToken: stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Worker đang tắt theo yêu cầu hệ thống.
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Lỗi không mong muốn khi xử lý thông điệp (DeliveryTag={DeliveryTag}). Từ chối với requeue=false.",
                ea.DeliveryTag);

            if (channel.IsOpen)
            {
                try
                {
                    await channel.BasicNackAsync(
                        deliveryTag: ea.DeliveryTag,
                        multiple: false,
                        requeue: false,
                        cancellationToken: CancellationToken.None);
                }
                catch (Exception nackEx)
                {
                    _logger.LogError(nackEx, "Không thể gửi NACK cho DeliveryTag={DeliveryTag}.", ea.DeliveryTag);
                }
            }
        }
    }
}
