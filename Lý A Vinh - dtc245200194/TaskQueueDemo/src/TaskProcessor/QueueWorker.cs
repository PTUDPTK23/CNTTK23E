
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Messaging.Contracts;
using System.Text;
using System.Text.Json;

namespace TaskProcessor;

public class QueueWorker : BackgroundService
{
    private readonly IConnection _connection;
    private readonly ILogger<QueueWorker> _logger;
    private readonly IConfiguration _configuration;

    public QueueWorker(
        IConnection connection,
        ILogger<QueueWorker> logger,
        IConfiguration configuration)
    {
        _connection = connection;
        _logger = logger;
        _configuration = configuration;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var workerName =
            _configuration["Worker:Name"] ?? "W1";

        var delaySeconds =
            _configuration.GetValue<int>("Worker:DelaySeconds", 2);

        var prefetchCount =
            _configuration.GetValue<ushort>("Worker:PrefetchCount", 1);

        // Tạo RabbitMQ channel
        await using var channel =
            await _connection.CreateChannelAsync(
                cancellationToken: stoppingToken);

        // Khai báo hàng đợi
        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // Giới hạn số message chưa ACK
        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: prefetchCount,
            global: false,
            cancellationToken: stoppingToken);

        // Tạo consumer
        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                // Đọc nội dung message
                var json = Encoding.UTF8.GetString(
                    ea.Body.Span);

                var task = JsonSerializer.Deserialize<TaskMessage>(
                    json);

                if (task == null)
                {
                    throw new JsonException(
                        "Message không hợp lệ.");
                }

                _logger.LogInformation(
                    "[{Worker}] Nhận công việc: {TaskId} - {TaskName}",
                    workerName,
                    task.TaskId,
                    task.TaskName);

                // Mô phỏng xử lý công việc
                await Task.Delay(
                    TimeSpan.FromSeconds(delaySeconds),
                    stoppingToken);

                _logger.LogInformation(
                    "[{Worker}] Hoàn thành công việc: {TaskId}",
                    workerName,
                    task.TaskId);

                // ACK: xác nhận xử lý thành công
                await channel.BasicAckAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                _logger.LogError(
                    ex,
                    "[{Worker}] Message không hợp lệ",
                    workerName);

                // NACK: không đưa message lỗi trở lại queue
                await channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                // Worker đang dừng
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "[{Worker}] Lỗi khi xử lý công việc",
                    workerName);

                // NACK: đưa công việc trở lại queue
                await channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
        };

        // Bắt đầu nhận message
        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation(
            "[{Worker}] Đang lắng nghe queue: {QueueName}",
            workerName,
            QueueNames.TaskQueue);

        // Giữ Worker chạy cho đến khi nhận yêu cầu dừng
        await Task.Delay(
            Timeout.Infinite,
            stoppingToken);
    }
}
