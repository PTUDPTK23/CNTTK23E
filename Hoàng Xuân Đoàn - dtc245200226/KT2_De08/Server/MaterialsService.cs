using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Workshop;

public sealed class MaterialsService : Materials.MaterialsBase
{
    private const string QueueName = "workshop.materials";

    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ItemCode) || request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã mặt hàng không được để trống và số lượng phải lớn hơn 0."));
        }

        var ticketId = Guid.NewGuid().ToString("N");
        var message = JsonSerializer.SerializeToUtf8Bytes(new MaterialTicket(
            ticketId,
            request.ItemCode,
            request.Quantity));

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(
            cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: false,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            body: message,
            cancellationToken: context.CancellationToken);

        return new IssueMaterialsReply { TicketId = ticketId };
    }

    private sealed record MaterialTicket(string TicketId, string ItemCode, int Quantity);
}
