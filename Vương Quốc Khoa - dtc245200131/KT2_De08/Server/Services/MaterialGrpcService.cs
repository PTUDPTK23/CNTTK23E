using Grpc.Core;
using Server.Models;
using WorkshopMaterials.Grpc;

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

        var slipId = Guid.NewGuid().ToString();
        var itemCode = request.ItemCode.Trim();
        var message = new MaterialIssueMessage(slipId, itemCode, request.Quantity);

        try
        {
            await _publisher.PublishMaterialIssueAsync(message, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(
                StatusCode.DeadlineExceeded,
                "Yêu cầu đã bị hủy hoặc quá thời gian chờ khi gửi thông điệp tới RabbitMQ."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Không thể gửi phiếu {SlipId} tới RabbitMQ.", slipId);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Không thể gửi thông điệp tới RabbitMQ: {ex.Message}"));
        }

        _logger.LogInformation(
            "Đã phát hành phiếu {SlipId} cho mặt hàng {ItemCode}, số lượng {Quantity}.",
            slipId,
            itemCode,
            request.Quantity);

        return new IssueMaterialsReply
        {
            SlipId = slipId
        };
    }
}
