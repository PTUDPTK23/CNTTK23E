using System.Text;
using System.Text.Json;
using Grpc.Core;
using Library.Transfer;
using RabbitMQ.Client;

namespace Library.Server;

public sealed class LibraryTransferService : LibraryTransfer.LibraryTransferBase
{
    private const string QueueName = "library.transfers";

    public override async Task<TransferBooksReply> TransferBooks(TransferBooksRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã đầu sách không được để trống."));
        if (request.CopyCount < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bản sách phải lớn hơn hoặc bằng 1."));

        // Chỉ dùng để mô phỏng timeout khi kiểm thử; mặc định không trì hoãn.
        if (int.TryParse(Environment.GetEnvironmentVariable("TRANSFER_DELAY_MS"), out var delayMs) && delayMs > 0)
            await Task.Delay(delayMs, context.CancellationToken);

        var ticket = new TransferTicket(Guid.NewGuid().ToString(), request.BookId, request.CopyCount);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(ticket));
        var factory = new ConnectionFactory { HostName = "localhost" };
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();
        channel.QueueDeclare(QueueName, durable: true, exclusive: false, autoDelete: false, arguments: null);
        var properties = channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.ContentType = "application/json";
        channel.ConfirmSelect();
        channel.BasicPublish("", QueueName, properties, body);
        channel.WaitForConfirmsOrDie();
        return new TransferBooksReply { TicketId = ticket.TicketId };
    }
}
