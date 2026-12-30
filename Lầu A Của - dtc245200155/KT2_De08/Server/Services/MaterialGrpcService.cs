using Grpc.Core;
using Workshop.Materials.Grpc;

namespace Server.Services;

public sealed class MaterialGrpcService : MaterialService.MaterialServiceBase
{
    private readonly RabbitMqPublisher _publisher;

    public MaterialGrpcService(RabbitMqPublisher publisher)
    {
        _publisher = publisher;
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
        var message = new MaterialSlipMessage(
            SlipId: slipId,
            ItemCode: request.ItemCode.Trim(),
            Quantity: request.Quantity);

        await _publisher.PublishAsync(message, context.CancellationToken);

        return new IssueMaterialsReply
        {
            SlipId = slipId
        };
    }
}
