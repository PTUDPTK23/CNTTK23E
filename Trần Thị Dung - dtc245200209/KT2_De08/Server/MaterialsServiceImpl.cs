using Grpc.Core;
using Workshop;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

public class MaterialsServiceImpl : MaterialsService.MaterialsServiceBase
{
    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ItemCode))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument,
                "Ma mat hang khong duoc de trong"));
        }

        if (request.Quantity <= 0)
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument,
                "So luong phai lon hon 0"));
        }

        string slipCode = Guid.NewGuid().ToString("N")[..8].ToUpper();

        var ticket = new
        {
            SlipCode = slipCode,
            ItemCode = request.ItemCode.Trim(),
            Quantity = request.Quantity,
            CreatedAt = DateTime.Now
        };

        string json = JsonSerializer.Serialize(ticket);

        try
        {
            var factory = new ConnectionFactory
            {
                HostName = "127.0.0.1"
            };

            await using var connection = await factory.CreateConnectionAsync();
            await using var channel = await connection.CreateChannelAsync();

            await channel.QueueDeclareAsync(
                queue: "workshop.materials",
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
                routingKey: "workshop.materials",
                mandatory: true,
                basicProperties: properties,
                body: Encoding.UTF8.GetBytes(json));

            Console.WriteLine("Da gui phieu: " + json);

            return new IssueMaterialsReply
            {
                SlipCode = slipCode
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine("Loi RabbitMQ: " + ex.Message);

            throw new RpcException(
                new Status(StatusCode.Unavailable,
                "Khong gui duoc phieu cap vat tu"));
        }
    }
}