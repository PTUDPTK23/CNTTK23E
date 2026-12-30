using System.Text.Json;
using Grpc.Core;
using Materials.Contracts;
using RabbitMQ.Client;

namespace Materials.Server.Services;

public sealed class MaterialsGrpcService : MaterialsService.MaterialsServiceBase
{
    private const string QueueName = "workshop.materials";

    public override Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ItemCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "Mã mặt hàng không được để trống."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "Số lượng phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = $"PX-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..28];
        var message = new MaterialTicket
        {
            TicketId = ticketId,
            ItemCode = request.ItemCode.Trim(),
            Quantity = request.Quantity
        };

        var body = JsonSerializer.SerializeToUtf8Bytes(message);

        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            Port = 5672,
            UserName = "guest",
            Password = "guest"
        };

        // RabbitMQ.Client 6.x: publish đồng bộ. Chỉ trả lời sau khi BasicPublish hoàn tất.
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();

        // Queue được khai báo ngay tại publisher để worker có thể chạy trước gRPC server.
        channel.QueueDeclare(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var properties = channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.ContentType = "application/json";

        channel.BasicPublish(
            exchange: "",
            routingKey: QueueName,
            basicProperties: properties,
            body: body);

        return Task.FromResult(new IssueMaterialsReply { TicketId = ticketId });
    }

    private sealed class MaterialTicket
    {
        public string TicketId { get; init; } = "";
        public string ItemCode { get; init; } = "";
        public int Quantity { get; init; }
    }
}
