using Grpc.Core;
using Materials.Grpc;

namespace Server.Services;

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

        var itemCode = request.ItemCode.Trim();
        var ticketId = $"VT-{Guid.NewGuid():N}"[..11].ToUpperInvariant();
        var message = new MaterialIssueMessage(ticketId, itemCode, request.Quantity);

        await _publisher.PublishAsync(message, context.CancellationToken);

        _logger.LogInformation(
            "Đã phát hành và gửi phiếu {TicketId} (mặt hàng: {ItemCode}, số lượng: {Quantity}) vào hàng đợi {QueueName}.",
            ticketId, itemCode, request.Quantity, RabbitMqPublisher.QueueName);

        return new IssueMaterialsReply
        {
            TicketId = ticketId
        };
    }
}
