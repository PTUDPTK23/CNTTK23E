// Sinh viên: Nguyễn Doãn Thành Long - MSSV: dtc245200327 - Mã đề 08
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Workshop.Grpc;

namespace Server.Services;

public class WorkshopMaterialsService(IConnection connection) : WorkshopMaterials.WorkshopMaterialsBase
{
    private const string QueueName = "workshop.materials";

    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request, ServerCallContext context)
    {
        // Kiểm tra dữ liệu trước khi gửi thông điệp
        if (string.IsNullOrWhiteSpace(request.ItemCode))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã mặt hàng không được trống."));
        if (request.Quantity < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số lượng phải từ 1 trở lên."));

        var ticket = new MaterialTicket(Guid.NewGuid().ToString(), request.ItemCode, request.Quantity);
        var body = JsonSerializer.SerializeToUtf8Bytes(ticket);

        // Bật publisher confirm: BasicPublishAsync chỉ hoàn tất khi broker đã xác nhận
        var options = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(options, context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: context.CancellationToken);

        // Default exchange (""): routing key chính là tên hàng đợi
        await channel.BasicPublishAsync(
            exchange: "", routingKey: QueueName, mandatory: true,
            basicProperties: new BasicProperties { Persistent = true, ContentType = "application/json" },
            body: body, cancellationToken: context.CancellationToken);

        return new IssueMaterialsReply { TicketId = ticket.TicketId };
    }
}

public record MaterialTicket(string TicketId, string ItemCode, int Quantity);
