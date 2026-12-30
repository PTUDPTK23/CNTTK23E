using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<MaterialWorkerService>();

using var host = builder.Build();
await host.RunAsync();

public sealed record MaterialIssueMessage(string TicketId, string ItemCode, int Quantity);

public sealed class MaterialWorkerService : BackgroundService
{
    private const string QueueName = "workshop.materials";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private IConnection? _connection;
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await _channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            if (_channel is null)
            {
                return;
            }

            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.Span);
                var message = JsonSerializer.Deserialize<MaterialIssueMessage>(json, JsonOptions);

                if (message is null ||
                    string.IsNullOrWhiteSpace(message.TicketId) ||
                    string.IsNullOrWhiteSpace(message.ItemCode) ||
                    message.Quantity < 1)
                {
                    throw new JsonException("Nội dung JSON thiếu trường bắt buộc hoặc giá trị không hợp lệ.");
                }

                Console.WriteLine(
                    $"[Phiếu lĩnh vật tư] Mã phiếu: {message.TicketId} | Mã mặt hàng: {message.ItemCode} | Số lượng: {message.Quantity}");

                await _channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                Console.WriteLine(
                    $"[Lỗi JSON] Từ chối thông điệp (deliveryTag={ea.DeliveryTag}, requeue=false): {ex.Message}");
                await _channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false, cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"[Lỗi xử lý] Từ chối thông điệp (deliveryTag={ea.DeliveryTag}, requeue=false): {ex.Message}");
                await _channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false, cancellationToken: stoppingToken);
            }
        };

        await _channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}' (autoAck=false)...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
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
