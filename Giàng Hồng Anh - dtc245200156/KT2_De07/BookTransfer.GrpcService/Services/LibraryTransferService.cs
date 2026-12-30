using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using BookTransfer.Grpc;

namespace BookTransfer.GrpcService.Services;

public class LibraryTransferService : LibraryService.LibraryServiceBase
{
    private const string QueueName = "library.transfers";

    public override async Task<TransferReply> TransferBooks(TransferRequest request, ServerCallContext context)
    {
        // Yêu cầu 4: Kiểm tra dữ liệu hợp lệ
        if (string.IsNullOrWhiteSpace(request.BookCode))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã đầu sách không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        // Yêu cầu 5: Sinh mã phiếu mới và tạo JSON
        var slipId = Guid.NewGuid().ToString();
        var payload = new
        {
            SlipId = slipId,
            BookCode = request.BookCode.Trim(),
            Quantity = request.Quantity
        };
        string jsonMessage = JsonSerializer.Serialize(payload);
        var body = Encoding.UTF8.GetBytes(jsonMessage);

        // Yêu cầu 6: Khai báo hàng đợi và gửi qua default exchange (RabbitMQ.Client 7.x async API)
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(options: null, cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var properties = new BasicProperties
        {
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty, // Default exchange
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: context.CancellationToken);

        // Chỉ trả phản hồi sau khi thao tác gửi hoàn tất
        return new TransferReply
        {
            SlipId = slipId
        };
    }
}