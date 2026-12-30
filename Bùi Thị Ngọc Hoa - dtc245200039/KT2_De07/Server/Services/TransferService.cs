using System.Text;
using System.Text.Json;
using Grpc.Core;
using LibraryTransfer.Grpc;
using RabbitMQ.Client;

namespace Server.Services;

public class TransferService : LibraryTransferService.LibraryTransferServiceBase
{
    private const string QueueName = "library.transfers";

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookId))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã đầu sách không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Copies < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N")[..8].ToUpper();
        var payload = new
        {
            TicketId = ticketId,
            BookId = request.BookId.Trim(),
            Copies = request.Copies
        };

        string jsonMessage = JsonSerializer.Serialize(payload);
        byte[] body = Encoding.UTF8.GetBytes(jsonMessage);

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var properties = new BasicProperties
        {
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body);

        return new TransferBooksReply
        {
            TicketId = ticketId
        };
    }
}