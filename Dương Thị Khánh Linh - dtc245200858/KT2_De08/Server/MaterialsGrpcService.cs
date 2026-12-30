using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Workshop.Materials.Contracts;

namespace Workshop.Materials.Server;

public sealed class MaterialsGrpcService(MaterialPublisher publisher) : MaterialsService.MaterialsServiceBase
{
    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ItemCode) || request.Quantity < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Mã mặt hàng không được để trống và số lượng phải từ 1 trở lên."));
        }

        var ticketCode = Guid.NewGuid().ToString();
        var payload = JsonSerializer.Serialize(new MaterialIssueMessage(
            ticketCode, request.ItemCode, request.Quantity));

        await publisher.PublishAsync(payload, context.CancellationToken);
        return new IssueMaterialsReply { TicketCode = ticketCode };
    }
}

public sealed record MaterialIssueMessage(string TicketCode, string ItemCode, int Quantity);

public sealed class MaterialPublisher : IAsyncDisposable
{
    private const string QueueName = "workshop.materials";
    private readonly IConnection connection;
    private readonly IChannel channel;

    public MaterialPublisher()
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        connection = factory.CreateConnectionAsync().GetAwaiter().GetResult();
        channel = connection.CreateChannelAsync().GetAwaiter().GetResult();
        channel.QueueDeclareAsync(QueueName, durable: false, exclusive: false, autoDelete: false)
            .GetAwaiter().GetResult();
    }

    public async Task PublishAsync(string payload, CancellationToken cancellationToken)
    {
        var body = System.Text.Encoding.UTF8.GetBytes(payload);
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            body: body,
            cancellationToken: cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await channel.DisposeAsync();
        await connection.DisposeAsync();
    }
}
