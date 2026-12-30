using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Test02Starter;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listenOptions =>
        listenOptions.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2);
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<IConnectionFactory>(_ => new ConnectionFactory
{
    HostName = "localhost",
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(2)
});
builder.Services.AddSingleton<RabbitIssuePublisher>();

var app = builder.Build();
app.MapGrpcService<IssueGrpcService>();
app.MapGet("/", () => "Test02Starter gRPC server is running");
app.Run();

public sealed class RabbitIssuePublisher : IAsyncDisposable
{
    private readonly IConnectionFactory _factory;
    private IConnection? _connection;
    private IChannel? _channel;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public RabbitIssuePublisher(IConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task PublishAsync(object issue, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_channel is null)
            {
                _connection = await _factory.CreateConnectionAsync(cancellationToken);
                _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
                await _channel.QueueDeclareAsync("issue", durable: true, exclusive: false, autoDelete: false,
                    cancellationToken: cancellationToken);
            }

            var json = JsonSerializer.Serialize(issue);
            var body = Encoding.UTF8.GetBytes(json);
            await _channel.BasicPublishAsync("", "issue", body, cancellationToken);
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

public sealed class IssueGrpcService : IssueService.IssueServiceBase
{
    private readonly RabbitIssuePublisher _publisher;

    public IssueGrpcService(RabbitIssuePublisher publisher)
    {
        _publisher = publisher;
    }

    public override Task<IssueReply> SubmitIssue(IssueRequest request, ServerCallContext context)
        => CreateIssueAsync(request, context);

    public override Task<IssueReply> IssueMaterials(IssueRequest request, ServerCallContext context)
        => CreateIssueAsync(request, context);

    private async Task<IssueReply> CreateIssueAsync(IssueRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.MachineCode))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã máy không được để trống."));

        if (request.Quantity < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số lượng phải lớn hơn hoặc bằng 1."));

        var ticketId = $"ISS-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..24];
        var message = new
        {
            ticketId,
            machineCode = request.MachineCode.Trim(),
            quantity = request.Quantity,
            title = request.Title?.Trim() ?? string.Empty,
            description = request.Description?.Trim() ?? string.Empty,
            requestedBy = request.RequestedBy?.Trim() ?? string.Empty,
            createdAt = DateTime.UtcNow
        };

        try
        {
            await _publisher.PublishAsync(message, context.CancellationToken);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Unavailable,
                $"Không thể gửi yêu cầu vào RabbitMQ: {ex.Message}", ex));
        }

        return new IssueReply
        {
            TicketId = ticketId,
            Status = "SUBMITTED",
            Message = "Yêu cầu đã được đưa vào hàng đợi xử lý."
        };
    }
}
