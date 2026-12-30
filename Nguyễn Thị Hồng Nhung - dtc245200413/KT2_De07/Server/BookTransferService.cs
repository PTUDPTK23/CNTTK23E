using Grpc.Core;
using LibraryTransfers;
using System.Text.Json;
using RabbitMQ.Client;

namespace Server;

public class BookTransferService : LibraryService.LibraryServiceBase
{
    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request, ServerCallContext context)
    {
        // Cau 4: Kiem tra du lieu
        if (string.IsNullOrWhiteSpace(request.BookId)
            || request.Quantity < 1)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Du lieu khong hop le"));
        }

        // Cau 5: Tao phieu moi
        var ticket = new TransferTicket
        {
            TicketId = Guid.NewGuid().ToString(),
            BookId = request.BookId,
            Quantity = request.Quantity
        };

        byte[] body = JsonSerializer.SerializeToUtf8Bytes(ticket);

        // Cau 6: Ket noi RabbitMQ
        var factory = new ConnectionFactory
        {
            HostName = "localhost"
        };

        await using var connection =
            await factory.CreateConnectionAsync(context.CancellationToken);

        var options = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        await using var channel =
            await connection.CreateChannelAsync(
                options, context.CancellationToken);

        // Khai bao hang doi
        await channel.QueueDeclareAsync(
            queue: "library.transfers",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        // Gui thong diep
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: "library.transfers",
            mandatory: true,
            basicProperties: new BasicProperties
            {
                ContentType = "application/json",
                Persistent = true
            },
            body: body,
            cancellationToken: context.CancellationToken);

        // Gui thanh cong moi tra ma phieu
        return new TransferBooksReply
        {
            TicketId = ticket.TicketId
        };
    }
}