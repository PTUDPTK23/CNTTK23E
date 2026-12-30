using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Shared;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
    options.ListenLocalhost(5000, endpoint => endpoint.Protocols = HttpProtocols.Http2));
builder.Services.AddGrpc();
builder.Services.AddSingleton<IssuePublisher>();
var app = builder.Build();
app.MapGrpcService<IssueMaterialsService>();
app.Run();

public sealed class IssueMaterialsService(IssuePublisher publisher) : Materials.MaterialsBase
{
    public override async Task<IssueMaterialsReply> IssueMaterials(IssueMaterialsRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ItemCode) || request.Quantity < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Mã mặt hàng không được trống và số lượng phải từ 1."));

        var receiptCode = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        var json = JsonSerializer.Serialize(new MaterialIssueMessage(receiptCode, request.ItemCode.Trim(), request.Quantity));
        await publisher.PublishAsync(json, context.CancellationToken);
        return new IssueMaterialsReply { ReceiptCode = receiptCode };
    }
}

public sealed record MaterialIssueMessage(string ReceiptCode, string ItemCode, int Quantity);

public sealed class IssuePublisher : IAsyncDisposable
{
    private const string Queue = "workshop.materials";
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(string json, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_connection is not { IsOpen: true } || _channel is not { IsOpen: true })
            {
                if (_channel is not null) await _channel.DisposeAsync();
                if (_connection is not null) await _connection.DisposeAsync();

                var factory = new ConnectionFactory { HostName = "localhost" };
                _connection = await factory.CreateConnectionAsync(cancellationToken);
                _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
                await _channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
            }

            // Empty exchange name selects RabbitMQ's default exchange.
            await _channel!.BasicPublishAsync(string.Empty, Queue, Encoding.UTF8.GetBytes(json), cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        _gate.Dispose();
    }
}
