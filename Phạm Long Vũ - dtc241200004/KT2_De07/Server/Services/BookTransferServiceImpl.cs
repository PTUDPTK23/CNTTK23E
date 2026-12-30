using System.Text;
using System.Text.Json;
using BookTransfer.Grpc;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

public sealed record TransferJobMessage(string ma_phieu, string sach, int so_ban);

public sealed class BookTransferServiceImpl(IConfiguration configuration)
    : BookTransferService.BookTransferServiceBase
{
    private const string QueueName = "library.transfers";
    private readonly string _hostName = configuration["RabbitMQ:HostName"] ?? "localhost";

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Sach))
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "Ma dau sach khong duoc de trong hoac chi chua khoang trang."));

        if (request.SoBan < 1)
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "So ban sach phai lon hon hoac bang 1."));

        var maPhieu = $"TRF-{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        var payload = new TransferJobMessage(maPhieu, request.Sach.Trim(), request.SoBan);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

        var factory = new ConnectionFactory { HostName = _hostName };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName, durable: true, exclusive: false,
            autoDelete: false, arguments: null, cancellationToken: context.CancellationToken);

        var props = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = maPhieu,
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: context.CancellationToken);

        Console.WriteLine($"[Server] Da gui phieu {maPhieu}: {payload.sach} x{payload.so_ban}");
        return new TransferBooksReply { MaPhieu = maPhieu };
    }
}
