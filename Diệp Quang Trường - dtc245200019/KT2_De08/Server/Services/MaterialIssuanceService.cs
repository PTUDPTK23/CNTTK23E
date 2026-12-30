using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Server.Models;
using WorkshopMaterials.Contracts;

namespace Server.Services;

/// <summary>
/// Dịch vụ gRPC tiếp nhận phiếu lĩnh vật tư và gửi thông điệp tới RabbitMQ.
/// </summary>
public sealed class MaterialIssuanceService : MaterialService.MaterialServiceBase
{
    public const string QueueName = "workshop.materials";

    private readonly IConfiguration _configuration;
    private readonly ILogger<MaterialIssuanceService> _logger;

    public MaterialIssuanceService(
        IConfiguration configuration,
        ILogger<MaterialIssuanceService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        // Yêu cầu 4: Kiểm tra dữ liệu trước khi gửi thông điệp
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
                "Số lượng vật tư phải lớn hơn hoặc bằng 1."));
        }

        // Yêu cầu 5: Sinh mã phiếu mới và tạo thông điệp JSON
        var ticketId = $"PX-{Guid.NewGuid():N}"[..11].ToUpperInvariant();
        var itemCode = request.ItemCode.Trim();

        var message = new MaterialIssueMessage(
            TicketId: ticketId,
            ItemCode: itemCode,
            Quantity: request.Quantity);

        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        // Yêu cầu 6: Khai báo hàng đợi workshop.materials và gửi qua default exchange với routing key phù hợp
        var hostName = _configuration["RabbitMQ:HostName"] ?? "localhost";
        var factory = new ConnectionFactory { HostName = hostName };

        try
        {
            await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

            await channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: context.CancellationToken);

            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json"
            };

            await channel.BasicPublishAsync(
                exchange: "",
                routingKey: QueueName,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: context.CancellationToken);

            _logger.LogInformation(
                "Đã cấp phiếu {TicketId} (Mã hàng: {ItemCode}, Số lượng: {Quantity}) vào hàng đợi {Queue}.",
                ticketId,
                itemCode,
                request.Quantity,
                QueueName);

            // Chỉ trả phản hồi thành công sau khi thao tác gửi hoàn tất
            return new IssueMaterialsReply
            {
                TicketId = ticketId
            };
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Yêu cầu đã bị hủy hoặc hết thời gian chờ."));
        }
        catch (BrokerUnreachableException ex)
        {
            _logger.LogError(ex, "Không thể kết nối RabbitMQ tại {HostName}.", hostName);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                "RabbitMQ hiện không khả dụng."));
        }
    }
}
