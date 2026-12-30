using System.Text;
using System.Text.Json;
using Grpc.Core;
using LibraryTransfers;
using RabbitMQ.Client;

namespace Server;

public sealed class TransferService : LibraryTransfer.LibraryTransferBase
{
    private const string QueueName = "library.transfers";
    private const string RoutingKey = "library.transfers";

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã đầu sách không được để trống."));
        }

        if (request.CopyCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        var transferId = Guid.NewGuid().ToString("N");
        var message = JsonSerializer.Serialize(new TransferMessage(
            transferId,
            request.BookCode,
            request.CopyCount));

        if (int.TryParse(
                Environment.GetEnvironmentVariable("TRANSFER_TEST_DELAY_MS"),
                out var testDelayMs) &&
            testDelayMs > 0)
        {
            await Task.Delay(testDelayMs, context.CancellationToken);
        }

        await PublishAsync(message, context.CancellationToken);

        return new TransferBooksReply
        {
            TransferId = transferId
        };
    }

    private static async Task PublishAsync(
        string message,
        CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost",
            UserName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "guest",
            Password = Environment.GetEnvironmentVariable("RABBITMQ_PASSWORD") ?? "guest"
        };

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };
        var body = Encoding.UTF8.GetBytes(message);

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: RoutingKey,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    private sealed record TransferMessage(
        string TransferId,
        string BookCode,
        int CopyCount);
}
