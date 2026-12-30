using System.Text.Json;
using Grpc.Core;
using Library.Contracts;
using RabbitMQ.Client;

namespace Library.GrpcServer.Services;

public sealed class LibraryGrpcService : LibraryService.LibraryServiceBase
{
    private const string QueueName = "library.transfers";

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        // Yêu cầu 4: kiểm tra dữ liệu trước khi gửi RabbitMQ.
        if (string.IsNullOrWhiteSpace(request.BookCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã đầu sách không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        // Yêu cầu 5: sinh một mã phiếu và dùng cùng mã trong JSON + reply.
        var transferId = Guid.NewGuid().ToString("N");
        var transfer = new TransferMessage(
            transferId,
            request.BookCode.Trim(),
            request.Quantity);

        try
        {
            var factory = new ConnectionFactory
            {
                HostName = "localhost",
                UserName = "guest",
                Password = "guest"
            };

            await using var connection =
                await factory.CreateConnectionAsync(context.CancellationToken);

            await using var channel =
                await connection.CreateChannelAsync(
                    cancellationToken: context.CancellationToken);

            // Yêu cầu 6: khai báo queue và publish qua default exchange.
            await channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: context.CancellationToken);

            byte[] body = JsonSerializer.SerializeToUtf8Bytes(transfer);

            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json"
            };

            await channel.BasicPublishAsync(
                exchange: "",
                routingKey: QueueName,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: context.CancellationToken);

            // Chỉ trả reply sau khi lệnh publish hoàn tất.
            return new TransferBooksReply
            {
                TransferId = transferId
            };
        }
        catch (OperationCanceledException)
        {
            throw new RpcException(new Status(
                StatusCode.Cancelled,
                "Yêu cầu điều chuyển đã bị hủy."));
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Không thể gửi phiếu tới RabbitMQ: {ex.Message}"));
        }
    }
}
