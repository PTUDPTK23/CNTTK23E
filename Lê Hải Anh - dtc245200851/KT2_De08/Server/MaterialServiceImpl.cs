using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Workshop;

public class MaterialServiceImpl : MaterialService.MaterialServiceBase
{
    public override async Task<IssueReply> IssueMaterials(IssueRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ItemCode) || request.Quantity < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Mã mặt hàng không được trống và số lượng phải từ 1 trở lên."));

        var ticket = new MaterialTicket(Guid.NewGuid().ToString("N"), request.ItemCode, request.Quantity);
        var token = context.CancellationToken;
        await using var connection = await MaterialTicket.CreateFactory().CreateConnectionAsync(token);
        var options = new CreateChannelOptions(publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(options, token);
        await channel.QueueDeclareAsync(MaterialTicket.QueueName, durable: true,
            exclusive: false, autoDelete: false, cancellationToken: token);

        await channel.BasicPublishAsync(exchange: "", routingKey: MaterialTicket.QueueName,
            mandatory: true, basicProperties: new BasicProperties { Persistent = true },
            body: JsonSerializer.SerializeToUtf8Bytes(ticket), cancellationToken: token);

        return new IssueReply { TicketId = ticket.TicketId };
    }
}
