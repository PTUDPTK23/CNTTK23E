
using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

public class QueueWorker : BackgroundService
{
    private readonly IConnection _connection;
    private readonly IConfiguration _configuration;
    private IChannel? _channel;

    private string _workerName = "W1";
    private int _prefetchCount = 1;

    private int _totalProcessed = 0;
    private int _totalNacks = 0;

    public QueueWorker(
        IConnection connection,
        IConfiguration configuration)
    {
        _connection = connection;
        _configuration = configuration;

        _workerName = configuration["Worker:Name"] ?? "W1";

        _prefetchCount = int.TryParse(
            configuration["Worker:PrefetchCount"],
            out var count) && count > 0 ? count : 1;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        Console.WriteLine($"[{_workerName}] Worker dang chay...");

        _channel = await _connection.CreateChannelAsync();

        await _channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null
        );

        // Moi Worker chi nhan toi da PrefetchCount message chua ACK
        await _channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: (ushort)_prefetchCount,
            global: false
        );

        Console.WriteLine(
            $"[{_workerName}] PrefetchCount: {_prefetchCount}"
        );

        var consumer = new AsyncEventingBasicConsumer(_channel);

        consumer.ReceivedAsync += async (sender, ea) =>
        {
            string body = Encoding.UTF8.GetString(ea.Body.Span);

            TaskMessage? message;

            // Truong hop 1: Message hong hoac khong hop le
            try
            {
                message = JsonSerializer.Deserialize<TaskMessage>(body);

                if (message == null ||
                    string.IsNullOrWhiteSpace(message.TaskId) ||
                    string.IsNullOrWhiteSpace(message.TaskName) ||
                    message.Priority < 1 ||
                    message.Priority > 3)
                {
                    throw new JsonException("Message khong hop le");
                }
            }
            catch (JsonException)
            {
                Console.WriteLine(
                    $"[{_workerName}] Message hong -> NACK, requeue=false"
                );

                await _channel.BasicNackAsync(
                    ea.DeliveryTag,
                    multiple: false,
                    requeue: false
                );

                Interlocked.Increment(ref _totalNacks);
                return;
            }

            // Truong hop 2: Loi tam thoi
            if (message.TaskName.Contains(
                "tam-thoi",
                StringComparison.OrdinalIgnoreCase)
                && !ea.Redelivered)
            {
                Console.WriteLine(
                    $"[{_workerName}] {message.TaskId} loi tam thoi " +
                    "-> NACK, requeue=true"
                );

                await _channel.BasicNackAsync(
                    ea.DeliveryTag,
                    multiple: false,
                    requeue: true
                );

                Interlocked.Increment(ref _totalNacks);
                return;
            }

            // Uu tien 3 xu ly 1 giay, cac muc con lai xu ly 2 giay
            int delay = message.Priority == 3 ? 1 : 2;

            string redelivered = ea.Redelivered
                ? " (GIAO LAI)"
                : "";

            Console.WriteLine(
                $"[{_workerName}] Nhan {message.TaskId} " +
                $"(uu tien {message.Priority}): {message.TaskName}" +
                $"{redelivered} -> dang xu ly {delay}s..."
            );

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(delay),
                    stoppingToken
                );

                // Truong hop 3: Xu ly thanh cong -> ACK
                await _channel.BasicAckAsync(
                    ea.DeliveryTag,
                    multiple: false
                );

                int total = Interlocked.Increment(
                    ref _totalProcessed
                );

                Console.WriteLine(
                    $"[{_workerName}] Xong {message.TaskId} -> ACK. " +
                    $"Tong: {total}"
                );
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                // Message chua ACK se duoc RabbitMQ giao lai
                // khi channel dong.
                return;
            }
        };

        await _channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer
        );

        Console.WriteLine($"[{_workerName}] Dang cho Message...");

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override async Task StopAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine($"[{_workerName}] Dang dung...");

        await base.StopAsync(cancellationToken);

        Console.WriteLine(
            $"[{_workerName}] Tong ket: " +
            $"{_totalProcessed} viec hoan thanh, " +
            $"{_totalNacks} lan NACK"
        );

        if (_channel != null)
        {
            await _channel.DisposeAsync();
        }
    }
}
