using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

public sealed class MaterialWorker : BackgroundService
{
    public const string QueueName = "workshop.materials";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ConnectionFactory _factory;
    private readonly ILogger<MaterialWorker> _logger;

    public MaterialWorker(IConfiguration configuration, ILogger<MaterialWorker> logger)
    {
        var hostName = configuration["RabbitMQ:HostName"]
            ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
            ?? "localhost";

        _factory = new ConnectionFactory
        {
            HostName = hostName
        };
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await _factory.CreateConnectionAsync(stoppingToken);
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
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.Span);
                var message = JsonSerializer.Deserialize<MaterialIssueMessage>(json, JsonOptions);

                if (message is null
                    || string.IsNullOrWhiteSpace(message.SlipId)
                    || string.IsNullOrWhiteSpace(message.ItemCode)
                    || message.Quantity < 1)
                {
                    _logger.LogWarning(
                        "Thông điệp không hợp lệ (thiếu trường hoặc dữ liệu sai), từ chối với requeue=false: {Payload}",
                        json);
                    await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
                    return;
                }

                Console.WriteLine(
                    $"Phiếu lĩnh vật tư | Mã phiếu: {message.SlipId} | Mã mặt hàng: {message.ItemCode} | Số lượng: {message.Quantity}");

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Thông điệp JSON sai cú pháp, từ chối với requeue=false để tiếp tục nhận phiếu kế tiếp.");
                await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi xử lý thông điệp, từ chối với requeue=false.");
                await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker đã sẵn sàng và đang lắng nghe hàng đợi '{QueueName}'...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Dừng worker gọn gàng khi nhận tín hiệu thoát.
        }
    }
}
