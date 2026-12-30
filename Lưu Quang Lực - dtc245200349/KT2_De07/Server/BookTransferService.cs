using Grpc.Core;
using Library;
using RabbitMQ.Client;
using System.Text.Json;

public class BookTransferService : BookTransfer.BookTransferBase
{
    public override async Task<TransferReply> TransferBooks(TransferRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookCode) || request.Copies < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Mã đầu sách không được trống và số bản phải từ 1 trở lên."));

        var ticket = new TransferTicket(Guid.NewGuid().ToString(), request.BookCode.Trim(), request.Copies);
        var token = context.CancellationToken;
        await using var connection = await TransferTicket.Factory().CreateConnectionAsync(token);
        // Chờ broker xác nhận phiếu trước khi trả mã cho client.
        await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true), token);
        await channel.QueueDeclareAsync(TransferTicket.Queue, durable: true, exclusive: false,
            autoDelete: false, cancellationToken: token);
        var properties = new BasicProperties { Persistent = true, ContentType = "application/json" };
        await channel.BasicPublishAsync(exchange: "", routingKey: TransferTicket.Queue, mandatory: true,
            basicProperties: properties, body: JsonSerializer.SerializeToUtf8Bytes(ticket), cancellationToken: token);
        return new TransferReply { TicketId = ticket.TicketId };
    }
}
