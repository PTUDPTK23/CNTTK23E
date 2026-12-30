using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Workshop;

public class MaterialsService : Materials.MaterialsBase
{
    private const string QueueName = "workshop.materials";

    public override async Task<IssueReply> IssueMaterials(IssueRequest request, ServerCallContext context)
    {
        // Câu 4: chặn yêu cầu sai
        if (string.IsNullOrWhiteSpace(request.ItemCode) || request.Quantity < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã hàng không được trống, số lượng phải từ 1 trở lên."));
        }

        // Câu 5: sinh mã phiếu, tạo thông điệp JSON
        var ticketId = Guid.NewGuid().ToString("N");
        var message = new MaterialMessage(ticketId, request.ItemCode, request.Quantity);
        var json = JsonSerializer.Serialize(message);
        Console.WriteLine(json);

        // Câu 6: khai báo hàng đợi rồi gửi thông điệp
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(queue: QueueName, durable: true, exclusive: false, autoDelete: false);

        var body = Encoding.UTF8.GetBytes(json);
        await channel.BasicPublishAsync(exchange: string.Empty, routingKey: QueueName, body: body);

        return new IssueReply { TicketId = ticketId };
    }
}

public record MaterialMessage(string TicketId, string ItemCode, int Quantity);