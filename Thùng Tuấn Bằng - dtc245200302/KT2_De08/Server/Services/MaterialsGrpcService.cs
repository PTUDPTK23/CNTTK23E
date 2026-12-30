using Grpc.Core;
using Materials.Contracts;

namespace Server.Services;

public sealed class MaterialsGrpcService : MaterialsService.MaterialsServiceBase
{
    private readonly IRabbitMqPublisher _publisher;
    private readonly ILogger<MaterialsGrpcService> _logger;

    public MaterialsGrpcService(
        IRabbitMqPublisher publisher,
        ILogger<MaterialsGrpcService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        // Yeu cau 4: Kiem tra du lieu hop le truoc khi gui thong diep
        if (string.IsNullOrWhiteSpace(request.ItemCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Ma mat hang khong duoc de trong hoac chi chua khoang trang."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "So luong vat tu phai lon hon hoac bang 1."));
        }

        // Yeu cau 5: Sinh ma phieu moi va tao noi dung JSON
        var slipId = $"PH-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var itemCode = request.ItemCode.Trim();

        var slipMessage = new MaterialSlipMessage
        {
            SlipId = slipId,
            ItemCode = itemCode,
            Quantity = request.Quantity
        };

        // Yeu cau 6: Gui vao hang doi workshop.materials, chi tra thanh cong sau khi gui xong
        try
        {
            await _publisher.PublishMaterialSlipAsync(slipMessage, context.CancellationToken);
            _logger.LogInformation(
                "Da gui phieu {SlipId} (Mat hang: {ItemCode}, So luong: {Quantity}) vao hang doi {QueueName}",
                slipId, itemCode, request.Quantity, RabbitMqPublisher.QueueName);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Yeu cau da bi huy hoac het han."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Khong the gui phieu {SlipId} len RabbitMQ.", slipId);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Khong the gui phieu vat tu len RabbitMQ: {ex.Message}"));
        }

        return new IssueMaterialsReply
        {
            SlipId = slipId
        };
    }
}
