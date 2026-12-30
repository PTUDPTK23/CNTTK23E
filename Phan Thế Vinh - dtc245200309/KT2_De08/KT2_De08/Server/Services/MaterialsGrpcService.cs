using Grpc.Core;
using Server.Models;
using WorkshopMaterials.Contracts;

namespace Server.Services;

public sealed class MaterialsGrpcService : MaterialsService.MaterialsServiceBase
{
    private readonly RabbitMqMaterialPublisher _publisher;

    public MaterialsGrpcService(RabbitMqMaterialPublisher publisher)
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

        var voucherCode = $"VT-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var voucher = new MaterialVoucher(voucherCode, request.ItemCode.Trim(), request.Quantity);

        await _publisher.PublishAsync(voucher, context.CancellationToken);

        return new IssueMaterialsReply
        {
            VoucherCode = voucherCode
        };
    }
}
