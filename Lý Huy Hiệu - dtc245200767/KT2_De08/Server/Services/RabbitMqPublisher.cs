using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace Server.Services;

// Thông điệp JSON của một phiếu cấp vật tư gửi lên RabbitMQ
public sealed record MaterialTicket(
    string TicketId,
    string ItemCode,
    int Quantity
);

// Dịch vụ gửi phiếu lên hàng đợi RabbitMQ (sử dụng API bất đồng bộ của RabbitMQ.Client v7)
public sealed class RabbitMqPublisher : IAsyncDisposable
{
    public const string QueueName = "workshop.materials";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly ConnectionFactory _factory;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqPublisher(string hostName = "localhost", int port = 5672)
    {
        _factory = new ConnectionFactory
        {
            HostName = hostName,
            Port = port
        };
    }

    // Đảm bảo đã có kết nối, channel bật publisher confirm và đã khai báo hàng đợi
    private async Task<IChannel> EnsureChannelAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true } && _channel is { IsOpen: true })
        {
            return _channel;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is not { IsOpen: true })
            {
                if (_connection is not null)
                {
                    await _connection.DisposeAsync();
                }

                _connection = await _factory.CreateConnectionAsync(cancellationToken);
            }

            if (_channel is not { IsOpen: true })
            {
                if (_channel is not null)
                {
                    await _channel.DisposeAsync();
                }

                // Bật publisher confirms để chắc chắn broker đã nhận thông điệp trước khi trả về
                var channelOptions = new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true);

                _channel = await _connection.CreateChannelAsync(channelOptions, cancellationToken);

                // Khai báo hàng đợi workshop.materials (đồng bộ tham số với Worker)
                await _channel.QueueDeclareAsync(
                    queue: QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: cancellationToken);
            }

            return _channel;
        }
        finally
        {
            _lock.Release();
        }
    }

    // Tuần tự hóa phiếu thành JSON và gửi qua default exchange với routingKey = workshop.materials
    public async Task PublishTicketAsync(MaterialTicket ticket, CancellationToken cancellationToken)
    {
        var channel = await EnsureChannelAsync(cancellationToken);

        var json = JsonSerializer.Serialize(ticket, JsonOptions);
        var body = Encoding.UTF8.GetBytes(json);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _lock.Dispose();
    }
}
