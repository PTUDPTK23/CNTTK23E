using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Library.Transfers;

internal sealed class BookTransferService(
    ConnectionFactory connectionFactory, ILogger<BookTransferService> logger)
    : BookTransfers.BookTransfersBase
{
    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookCode) || request.CopyCount < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Mã đầu sách phải có nội dung và số bản sách phải từ 1 trở lên."));
        }

        var ticket = new TransferTicket(Guid.NewGuid().ToString("N"), request.BookCode, request.CopyCount);
        var body = JsonSerializer.SerializeToUtf8Bytes(ticket);
        var cancellationToken = context.CancellationToken;

        try
        {
            await using var connection = await connectionFactory.CreateConnectionAsync(cancellationToken);
            await using var channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true),
                cancellationToken);

            await channel.QueueDeclareAsync(
                TransferTicket.QueueName, durable: true, exclusive: false, autoDelete: false,
                cancellationToken: cancellationToken);

            var properties = new BasicProperties { ContentType = "application/json", Persistent = true };
            await channel.BasicPublishAsync(
                exchange: string.Empty, routingKey: TransferTicket.QueueName, mandatory: true,
                basicProperties: properties, body: body, cancellationToken: cancellationToken);
        }
        catch (RabbitMQClientException exception)
        {
            logger.LogError(exception, "Không thể gửi phiếu {TicketCode} tới RabbitMQ.", ticket.TicketCode);
            throw new RpcException(new Status(StatusCode.Unavailable, "Không thể gửi phiếu tới RabbitMQ."));
        }

        return new TransferBooksReply { TicketCode = ticket.TicketCode };
    }
}
