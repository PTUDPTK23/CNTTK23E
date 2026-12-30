using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

public sealed class TransferWorker : BackgroundService
{
    public const string QueueName = "library.transfers";

    private IConnection? _connection;
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = "localhost"
        };

        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await _channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var body = ea.Body.ToArray();
            var json = Encoding.UTF8.GetString(body);

            try
            {
                var message = JsonSerializer.Deserialize<TransferMessage>(json);
                if (message is null
                    || string.IsNullOrWhiteSpace(message.TransferId)
                    || string.IsNullOrWhiteSpace(message.BookCode)
                    || message.Copies < 1)
                {
                    throw new JsonException("Du lieu JSON khong hop le hoac thieu truong bat buoc.");
                }

                Console.WriteLine($"Da xu ly phieu: {message.TransferId} | Ma sach: {message.BookCode} | So ban: {message.Copies}");
                await _channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"[Worker] Loi JSON sai cu phap (DeliveryTag={ea.DeliveryTag}): {ex.Message} -> Tu choi (requeue=false)");
                await _channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false);
            }
        };

        await _channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"[Worker] Da ket noi RabbitMQ va dang lang nghe queue '{QueueName}' (autoAck=false)...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }

        await base.StopAsync(cancellationToken);
    }
}
