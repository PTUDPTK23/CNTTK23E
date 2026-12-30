using System.Text;
using System.Text.Json;
using Grpc.Core;
using MaterialsContract;
using RabbitMQ.Client;

namespace Server.Services;

public class MaterialServiceImpl : MaterialService.MaterialServiceBase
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
                "Mã mặt hàng không được để trống và số lượng phải lớn hơn hoặc bằng 1."));
        }

        var slipId = $"SLIP-{Guid.NewGuid():N}"[..13].ToUpperInvariant();
        var message = new
        {
            SlipId = slipId,
            ItemCode = request.ItemCode,
            Quantity = request.Quantity
        };

        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var properties = new BasicProperties { Persistent = true };
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: context.CancellationToken);

        return new IssueMaterialsReply { SlipId = slipId };
    }
}
