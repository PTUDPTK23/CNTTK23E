using Grpc.Core;
using Server.Messaging;
using Server.Models;
using Workshop.Materials.Grpc;

namespace Server.Services;

public sealed class MaterialIssueGrpcService : MaterialIssueService.MaterialIssueServiceBase
{
    private readonly RabbitMqMaterialPublisher _publisher;
    private readonly ILogger<MaterialIssueGrpcService> _logger;

    public MaterialIssueGrpcService(
        RabbitMqMaterialPublisher publisher,
        ILogger<MaterialIssueGrpcService> logger)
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
                "Mã mặt hàng không được trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số lượng vật tư phải lớn hơn hoặc bằng 1."));
        }

        var itemCode = request.ItemCode.Trim();
        var voucherId = $"PX-{Guid.NewGuid():N}";
        var message = new MaterialIssueMessage(voucherId, itemCode, request.Quantity);

        await _publisher.PublishAsync(message, context.CancellationToken);

        _logger.LogInformation(
            "Đã gửi phiếu lĩnh vật tư {VoucherId} (Mặt hàng: {ItemCode}, Số lượng: {Quantity}) tới hàng đợi {QueueName}.",
            voucherId,
            itemCode,
            request.Quantity,
            RabbitMqMaterialPublisher.QueueName);

        return new IssueMaterialsReply
        {
            VoucherId = voucherId
        };
    }
}
