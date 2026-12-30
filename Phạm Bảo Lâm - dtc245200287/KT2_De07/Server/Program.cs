using System.Text;
using System.Text.Json;
using Grpc.Core;
using LibraryTransfers;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.ListenLocalhost(5000, listen =>
    listen.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2));
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<LibraryTransferServiceImpl>();
app.Run();

public sealed class LibraryTransferServiceImpl : LibraryTransferService.LibraryTransferServiceBase
{
    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookCode))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã đầu sách không được để trống."));

        if (request.Count < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số lượng phải lớn hơn 0."));

        var ticket = Guid.NewGuid().ToString("N");
        var json = JsonSerializer.Serialize(new
        {
            ticket,
            bookCode = request.BookCode,
            count = request.Count
        });

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync("library.transfers", durable: false,
            exclusive: false, autoDelete: false, arguments: null);
        await channel.BasicPublishAsync(exchange: "", routingKey: "library.transfers",
            body: Encoding.UTF8.GetBytes(json));

        return new TransferBooksReply { Ticket = ticket };
    }
}
