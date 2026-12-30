using System.Text.Json;
using Grpc.Core;
using LibraryTransfer;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
var port = int.TryParse(Environment.GetEnvironmentVariable("GRPC_PORT"), out var configuredPort)
    ? configuredPort
    : 5000;
builder.WebHost.ConfigureKestrel(options =>
    options.ListenAnyIP(port, endpoint => endpoint.Protocols = HttpProtocols.Http2));
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<TransferService>();
app.MapGet("/", () => "Library transfer gRPC service is running.");
app.Run();

public sealed class TransferService : LibraryTransferService.LibraryTransferServiceBase
{
    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookId) || request.BookCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã đầu sách không được để trống và số lượng phải lớn hơn 0."));
        }

        var receipt = Guid.NewGuid().ToString("N");
        var message = new TransferReceipt(receipt, request.BookId.Trim(), request.BookCount);
        var body = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);

        var factory = new ConnectionFactory
        {
            HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost",
            UserName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "library",
            Password = Environment.GetEnvironmentVariable("RABBITMQ_PASSWORD") ?? "library-dev"
        };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);
        await channel.QueueDeclareAsync(
            queue: "library.transfers",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: "library.transfers",
            mandatory: true,
            basicProperties: new BasicProperties { Persistent = true },
            body: body,
            cancellationToken: context.CancellationToken);

        return new TransferBooksReply { Receipt = JsonSerializer.Serialize(message, JsonOptions) };
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}

public sealed record TransferReceipt(string ReceiptId, string BookId, int BookCount);
