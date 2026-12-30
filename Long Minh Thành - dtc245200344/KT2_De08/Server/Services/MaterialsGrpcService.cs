using Grpc.Core;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;
using WorkshopMaterials;

namespace Server.Services;

public class MaterialsGrpcService : Materials.MaterialsBase
{
    public override async Task<IssueReply> IssueMaterials(
        IssueRequest request,
        ServerCallContext context)
    {
        // Yêu cầu 4: Kiểm tra dữ liệu
        if (string.IsNullOrWhiteSpace(request.ItemCode))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument,
                "Ma mat hang khong duoc de trong"));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument,
                "So luong phai lon hon hoac bang 1"));
        }

        // Yêu cầu 5: Tạo mã phiếu
        string ticketCode = "VT-" +
            Guid.NewGuid().ToString("N")[..8].ToUpper();

        var message = new
        {
            ticket_code = ticketCode,
            item_code = request.ItemCode,
            quantity = request.Quantity
        };

        string json = JsonSerializer.Serialize(message);
        byte[] body = Encoding.UTF8.GetBytes(json);

        // Yêu cầu 6: Gửi RabbitMQ
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            UserName = "guest",
            Password = "guest"
        };

        await using var connection =
            await factory.CreateConnectionAsync();

        await using var channel =
            await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: "workshop.materials",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: "workshop.materials",
            mandatory: true,
            basicProperties: properties,
            body: body);

        // Chỉ trả thành công sau khi gửi xong
        return new IssueReply
        {
            TicketCode = ticketCode
        };
    }
}
