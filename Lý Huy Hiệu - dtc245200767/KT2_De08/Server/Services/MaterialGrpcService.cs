using Grpc.Core;
using WorkshopMaterials.Grpc;

namespace Server.Services;

// Lớp dịch vụ gRPC kế thừa lớp cơ sở sinh từ tệp Protos/materials.proto
public sealed class MaterialGrpcService : MaterialService.MaterialServiceBase
{
    private readonly RabbitMqPublisher _publisher;
    private readonly ILogger<MaterialGrpcService> _logger;

    public MaterialGrpcService(RabbitMqPublisher publisher, ILogger<MaterialGrpcService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        // 1. Validate dữ liệu đầu vào trước khi gửi thông điệp lên RabbitMQ
        if (string.IsNullOrWhiteSpace(request.ItemCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã mặt hàng không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số lượng phải lớn hơn hoặc bằng 1."));
        }

        // 2. Sinh mã phiếu duy nhất và tạo thông điệp JSON
        var ticketId = $"PH-{Guid.NewGuid():N}".ToUpperInvariant();
        var itemCode = request.ItemCode.Trim();
        var ticket = new MaterialTicket(ticketId, itemCode, request.Quantity);

        // 3. Gửi phiếu lên RabbitMQ và chờ hoàn tất trước khi trả phản hồi thành công
        await _publisher.PublishTicketAsync(ticket, context.CancellationToken);

        _logger.LogInformation(
            "Đã phát hành phiếu {TicketId} cho mặt hàng {ItemCode} (số lượng: {Quantity}).",
            ticket.TicketId,
            ticket.ItemCode,
            ticket.Quantity);

        // 4. Trả về đúng chính mã phiếu vừa gửi lên RabbitMQ
        return new IssueMaterialsReply
        {
            TicketId = ticketId
        };
    }
}
