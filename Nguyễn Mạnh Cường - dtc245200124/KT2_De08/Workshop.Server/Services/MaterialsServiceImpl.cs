using Grpc.Core;
using Workshop.Contracts;

namespace Workshop.Server.Services;

public class MaterialsServiceImpl : MaterialsService.MaterialsServiceBase
{
    private readonly RabbitMqPublisher _publisher;
    private readonly ILogger<MaterialsServiceImpl> _logger;

    public MaterialsServiceImpl(RabbitMqPublisher publisher, ILogger<MaterialsServiceImpl> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        // Kiem tra du lieu dau vao truoc khi gui len hang doi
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
        var ticketCode = $"PX-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";

        await _publisher.PublishTicketAsync(ticketCode, itemCode, request.Quantity, context.CancellationToken);

        _logger.LogInformation("Đã cấp phiếu {TicketCode}: {ItemCode} x {Quantity}",
            ticketCode, itemCode, request.Quantity);

        return new IssueMaterialsReply
        {
            TicketCode = ticketCode
        };
    }
}
