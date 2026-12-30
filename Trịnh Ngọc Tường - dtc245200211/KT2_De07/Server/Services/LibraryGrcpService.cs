using Grpc.Core;
using Library.Grpc;
using System.Text.Json;
using RabbitMQ.Client;
using System.Text;
namespace Server.Services;

public class LibraryGrpcService : LibraryService.LibraryServiceBase
{
    
    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookId))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã đầu sách không được để trống."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        // Sinh mã phiếu một lần.
string transferId = Guid.NewGuid().ToString();

// Tạo JSON để gửi sang RabbitMQ ở ý 6.
string messageJson = JsonSerializer.Serialize(new
{
    TransferId = transferId,
    BookId = request.BookId,
    Quantity = request.Quantity
});

// Tạm in ra để kiểm tra nội dung JSON.
Console.WriteLine(messageJson);
var factory = new ConnectionFactory
{
    HostName = "localhost"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: "library.transfers",
    durable: false,
    exclusive: false,
    autoDelete: false,
    arguments: null);

byte[] body = Encoding.UTF8.GetBytes(messageJson);

await channel.BasicPublishAsync(
    exchange: "",
    routingKey: "library.transfers",
    body: body);

return new TransferBooksReply
{
    TransferId = transferId
};
    }
}
