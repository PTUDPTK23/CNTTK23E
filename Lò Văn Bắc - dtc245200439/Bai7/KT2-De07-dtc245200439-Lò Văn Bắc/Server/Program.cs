using LibraryTransfers;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;
using Grpc.Core;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<LibraryTransferService>();
app.Run();

sealed class LibraryTransferService : LibraryTransfer.LibraryTransferBase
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
                "Mã đầu sách không được để trống."));
        }

        if (request.CopyCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        var ticketCode = Guid.NewGuid().ToString("N");
        var message = new
        {
            ticketCode,
            bookCode = request.BookCode,
            copyCount = request.CopyCount
        };
        var body = Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(message, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));

        var factory = new ConnectionFactory
        {
            HostName = "localhost"
        };

        await using var connection =
            await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: context.CancellationToken);

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            body: body,
            cancellationToken: context.CancellationToken);

        return new TransferBooksReply
        {
            TicketCode = ticketCode
        };
    }
}
