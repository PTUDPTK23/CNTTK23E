using System.Text.Json;
using Grpc.Core;
using LibraryTransfers;
using RabbitMQ.Client;

public sealed class TransferService : BookTransfer.BookTransferBase
{
    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookCode) || request.Copies < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Ma dau sach khong duoc trong va so ban phai tu 1 tro len."));

        var message = new TransferMessage(
            Guid.NewGuid().ToString("N"), request.BookCode, request.Copies);
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(message);

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(
            cancellationToken: context.CancellationToken);
        var options = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(options,
            cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: TransferMessage.QueueName, durable: true, exclusive: false,
            autoDelete: false, arguments: null, cancellationToken: context.CancellationToken);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = message.TransferId,
            Persistent = true
        };
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: TransferMessage.QueueName,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: context.CancellationToken);

        return new TransferBooksReply { TransferId = message.TransferId };
    }
}
