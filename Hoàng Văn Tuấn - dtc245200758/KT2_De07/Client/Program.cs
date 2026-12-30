using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfers;

if (args.Length != 2)
{
    Console.Error.WriteLine("Cách dùng: Client <ma-dau-sach> <so-ban>");
    return 1;
}

if (!int.TryParse(args[1], out var copyCount))
{
    Console.Error.WriteLine("Số bản sách phải là số nguyên.");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new LibraryTransfer.LibraryTransferClient(channel);

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookCode = args[0],
            CopyCount = copyCount
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TransferId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("Lời gọi đã hết hạn sau 3 giây.");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Dữ liệu không hợp lệ: {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}
