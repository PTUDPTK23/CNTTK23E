using System.Text;
using System.Text.Json;
using Grpc.Core;
using LibraryTransfer;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;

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

app.MapGrpcService<LibraryTransferGrpcService>();
app.MapGet("/", () => "gRPC LibraryTransferService dang chay tren http://localhost:5000");

app.Run();

public sealed record TransferMessage(string ReceiptId, string BookId, int Copies);

public sealed class LibraryTransferGrpcService : LibraryTransferService.LibraryTransferServiceBase
{
    private const string QueueName = "library.transfers";

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Ma dau sach khong duoc de trong."));
        }

        if (request.Copies < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "So ban sach phai lon hon hoac bang 1."));
        }

        var receiptId = $"PH-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var message = new TransferMessage(receiptId, request.BookId.Trim(), request.Copies);
        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var properties = new BasicProperties { Persistent = true };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: context.CancellationToken);

        return new TransferBooksReply { ReceiptId = receiptId };
    }
}
