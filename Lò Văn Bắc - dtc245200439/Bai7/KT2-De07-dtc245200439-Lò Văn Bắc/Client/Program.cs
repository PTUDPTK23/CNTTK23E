using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfers;

if (args.Length != 2)
{
    Console.WriteLine("Cách dùng: dotnet run --project Client -- <ma-dau-sach> <so-ban>");
    return;
}

if (!int.TryParse(args[1], out var copyCount))
{
    Console.WriteLine("Số bản sách phải là số nguyên.");
    return;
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

    Console.WriteLine($"Mã phiếu: {reply.TicketCode}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi: lời gọi hết hạn sau 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
