using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BookTransfer.Contracts;
using Grpc.Core;
using RabbitMQ.Client;

public sealed class BookTransferService : BookTransfer.Contracts.BookTransfer.BookTransferBase
{
    private const string QueueName = "library.transfers";

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Book code must not be empty."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Quantity must be at least 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N");
        var message = new TransferMessage
        {
            TicketId = ticketId,
            BookCode = request.BookCode.Trim(),
            Quantity = request.Quantity
        };
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

        try
        {
            var factory = new ConnectionFactory
            {
                HostName = "localhost",
                Port = 5672,
                UserName = "guest",
                Password = "guest",
                RequestedConnectionTimeout = TimeSpan.FromSeconds(2)
            };

            using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
            using var channel = await connection.CreateChannelAsync(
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
                body: body,
                cancellationToken: context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not RpcException)
        {
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Could not publish book transfer to RabbitMQ: {ex.Message}"));
        }

        return new TransferBooksReply { TicketId = ticketId };
    }

    private sealed class TransferMessage
    {
        [JsonPropertyName("ticketId")]
        public string TicketId { get; init; } = string.Empty;

        [JsonPropertyName("bookCode")]
        public string BookCode { get; init; } = string.Empty;

        [JsonPropertyName("quantity")]
        public int Quantity { get; init; }
    }
}
