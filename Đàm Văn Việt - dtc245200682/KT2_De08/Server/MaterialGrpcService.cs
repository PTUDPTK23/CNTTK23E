using System.Text.Json;
using Grpc.Core;
using Materials;
using RabbitMQ.Client;
namespace Server;
public sealed class MaterialGrpcService : MaterialService.MaterialServiceBase
{
    public override async Task<IssueMaterialsReply> IssueMaterials(IssueMaterialsRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ItemCode) || request.Quantity < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Item code is required and quantity must be >= 1."));
        string issueId = Guid.NewGuid().ToString("N");
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(new {
            IssueId = issueId, ItemCode = request.ItemCode, Quantity = request.Quantity
        });
        try
        {
            var factory = new ConnectionFactory { HostName = "localhost", Port = 5673 };
            await using var connection = await factory.CreateConnectionAsync();
            await using var channel = await connection.CreateChannelAsync();
            await channel.QueueDeclareAsync(queue: "workshop.materials", durable: true,
                exclusive: false, autoDelete: false, arguments: null);
            await channel.BasicPublishAsync(exchange: "", routingKey: "workshop.materials",
                mandatory: false, basicProperties: new BasicProperties(), body: body);
            return new IssueMaterialsReply { IssueId = issueId };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            throw new RpcException(new Status(StatusCode.Unavailable, "Cannot send ticket. Check RabbitMQ on localhost."));
        }
    }
}
