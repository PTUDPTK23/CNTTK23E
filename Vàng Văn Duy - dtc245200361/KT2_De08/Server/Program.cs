using System.Text.Json;
using Grpc.Core;
using Grpc.AspNetCore.Server;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;
using Workshop.Materials;

const string queueName = "workshop.materials";

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
    options.ListenLocalhost(5000, listen => listen.Protocols = HttpProtocols.Http2));
builder.Services.AddGrpc();

var factory = new ConnectionFactory { HostName = "localhost" };
await using var rabbitConnection = await factory.CreateConnectionAsync();
await using var rabbitChannel = await rabbitConnection.CreateChannelAsync();
await rabbitChannel.QueueDeclareAsync(queueName, durable: true, exclusive: false, autoDelete: false);
builder.Services.AddSingleton<IChannel>(rabbitChannel);

var app = builder.Build();
app.MapGrpcService<MaterialsGrpcService>();
app.MapGet("/", () => "Materials gRPC server. Use a gRPC client.");
app.Run();

public sealed class MaterialsGrpcService(IChannel rabbitChannel) : MaterialsService.MaterialsServiceBase
{
    private static readonly SemaphoreSlim PublishLock = new(1, 1);

    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        var itemCode = request.ItemCode?.Trim();
        if (string.IsNullOrWhiteSpace(itemCode) || request.Quantity < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Mã mặt hàng không được để trống và số lượng phải lớn hơn 0."));
        }

        var receiptId = Guid.NewGuid().ToString("N");
        var payload = JsonSerializer.SerializeToUtf8Bytes(new MaterialsReceipt(
            receiptId, itemCode, request.Quantity));

        await PublishLock.WaitAsync(context.CancellationToken);
        try
        {
            await rabbitChannel.BasicPublishAsync(
                exchange: "",
                routingKey: "workshop.materials",
                mandatory: false,
                basicProperties: new BasicProperties { Persistent = true },
                body: payload,
                cancellationToken: context.CancellationToken);
        }
        finally
        {
            PublishLock.Release();
        }

        return new IssueMaterialsReply { ReceiptId = receiptId };
    }
}

public sealed record MaterialsReceipt(string ReceiptId, string ItemCode, int Quantity);
