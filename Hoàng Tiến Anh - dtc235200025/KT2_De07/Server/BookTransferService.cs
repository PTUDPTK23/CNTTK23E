using System.Text.Json;
using Grpc.Core;
using Library.Contracts;
using RabbitMQ.Client;

namespace Server;

public sealed class BookTransferService(ILogger<BookTransferService> logger)
    : LibraryService.LibraryServiceBase
{
    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookId) || request.Quantity < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Mã đầu sách không được trống và số bản sách phải lớn hơn hoặc bằng 1."));

        var transferId = Guid.NewGuid().ToString("N");
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            TransferId = transferId,
            BookId = request.BookId,
            Quantity = request.Quantity
        });
        try
        {
            var factory = new ConnectionFactory { HostName = "localhost" };
            await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
            await using var channel = await connection.CreateChannelAsync(
                cancellationToken: context.CancellationToken);
            await channel.QueueDeclareAsync(queue: "library.transfers", durable: true,
                exclusive: false, autoDelete: false, arguments: null,
                cancellationToken: context.CancellationToken);
            await channel.BasicPublishAsync(exchange: "", routingKey: "library.transfers",
                mandatory: false, basicProperties: new BasicProperties
                {
                    ContentType = "application/json",
                    Persistent = true
                }, body: body, cancellationToken: context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Không thể gửi phiếu {TransferId} đến RabbitMQ", transferId);
            throw new RpcException(new Status(StatusCode.Unavailable,
                "Không thể gửi phiếu đến RabbitMQ. Kiểm tra RabbitMQ trên localhost:5672."));
        }
        return new TransferBooksReply { TransferId = transferId };
    }
}
