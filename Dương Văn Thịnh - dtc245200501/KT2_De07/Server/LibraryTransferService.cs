using System.Text.Json;
using Grpc.Core;
using LibraryTransfers;
using RabbitMQ.Client;

internal sealed class LibraryTransferService : LibraryTransfer.LibraryTransferBase
{
    private const string QueueName = "library.transfers";

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã đầu sách không được để trống."));
        }

        if (request.CopyCount < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N");
        var message = new TransferMessage(ticketId, request.BookId, request.CopyCount);
        var body = JsonSerializer.SerializeToUtf8Bytes(message);

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(
            cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: false,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: new BasicProperties { ContentType = "application/json" },
            body: body,
            cancellationToken: context.CancellationToken);

        return new TransferBooksReply { TicketId = ticketId };
    }

    private sealed record TransferMessage(string TicketId, string BookId, int CopyCount);
}
