using System.Text.Json;
using Grpc.Core;
using Library.Grpc;
using Server.Models;

namespace Server.Services;

public sealed class LibraryTransferService : LibraryTransfer.LibraryTransferBase
{
    private readonly RabbitMqPublisher _publisher;

    public LibraryTransferService(RabbitMqPublisher publisher)
    {
        _publisher = publisher;
    }

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        Console.WriteLine($"[Server] Nhan yeu cau TransferBooks: BookCode='{request.BookCode}', Copies={request.Copies}");

        if (string.IsNullOrEmpty(request.BookCode))
        {
            Console.WriteLine("[Server] Tu choi (InvalidArgument): Ma dau sach rong.");
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Ma dau sach khong duoc rong."));
        }

        if (string.IsNullOrWhiteSpace(request.BookCode))
        {
            Console.WriteLine("[Server] Tu choi (InvalidArgument): Ma dau sach chi chua khoang trang.");
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Ma dau sach khong duoc chi chua khoang trang."));
        }

        if (request.Copies < 1)
        {
            Console.WriteLine("[Server] Tu choi (InvalidArgument): So ban sach phai lon hon hoac bang 1.");
            throw new RpcException(new Status(StatusCode.InvalidArgument, "So ban sach phai lon hon hoac bang 1."));
        }

        var transferId = Guid.NewGuid().ToString();
        var message = new TransferMessage
        {
            TransferId = transferId,
            BookCode = request.BookCode,
            Copies = request.Copies
        };

        var json = JsonSerializer.Serialize(message);
        Console.WriteLine($"[Server] Da tao phieu & JSON: {json}");

        await _publisher.PublishAsync(json, context.CancellationToken);
        Console.WriteLine($"[Server] Da gui thong diep len queue '{RabbitMqPublisher.QueueName}': {json}");

        return new TransferBooksReply
        {
            TransferId = transferId
        };
    }
}
