using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfers;

if (args.Length != 2 || !int.TryParse(args[1], out var copyCount))
{
    Console.Error.WriteLine("Cách dùng: Client <mã-đầu-sách> <số-bản-sách>");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new LibraryTransfer.LibraryTransferClient(channel);

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookId = args[0],
            CopyCount = copyCount
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException exception) when (exception.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("Yêu cầu hết thời gian chờ (3 giây).");
    return 1;
}
catch (RpcException exception) when (exception.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Dữ liệu không hợp lệ: {exception.Status.Detail}");
    return 1;
}
catch (RpcException exception)
{
    Console.Error.WriteLine($"Lỗi gRPC ({exception.StatusCode}): {exception.Status.Detail}");
    return 1;
}
