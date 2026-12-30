using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Materials.Contracts;

namespace Materials.GrpcServer.Services;

public sealed class MaterialsService : global::Materials.Contracts.MaterialsService.MaterialsServiceBase
{
    private const string QueueName = "workshop.materials";

    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        // Câu 4: xác thực trước khi kết nối/gửi RabbitMQ.
        if (string.IsNullOrWhiteSpace(request.ItemCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "Ma mat hang khong duoc de trong."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "So luong phai lon hon hoac bang 1."));
        }

        // Câu 5: tạo một mã phiếu duy nhất và dùng cùng mã trong JSON + reply.
        var slipId = Guid.NewGuid().ToString();
        var message = new MaterialMessage
        {
            MaterialSlipId = slipId,
            ItemCode = request.ItemCode.Trim(),
            Quantity = request.Quantity
        };
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(message);

        // Câu 6: default exchange (exchange = "") và routing key = tên queue.
        // Chỉ trả reply sau khi BasicPublishAsync hoàn tất.
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            Port = 5672,
            UserName = "printuser",
            Password = "printpass123"
        };

        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: false,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            body: body);

        return new IssueMaterialsReply { MaterialSlipId = slipId };
    }
}

public sealed class MaterialMessage
{
    public string MaterialSlipId { get; set; } = "";
    public string ItemCode { get; set; } = "";
    public int Quantity { get; set; }
}
