using Grpc.Core;
using Grpc.Net.Client;
using Library.Transfer;

if (args.Length != 2 || !int.TryParse(args[1], out var copyCount))
{
    Console.WriteLine("Cách dùng: Client <ma-dau-sach> <so-ban-sach>");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new LibraryTransfer.LibraryTransferClient(channel);
try
{
    var reply = await client.TransferBooksAsync(new TransferBooksRequest { BookId = args[0], CopyCount = copyCount },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("Yêu cầu hết thời gian chờ (DeadlineExceeded).");
    Environment.ExitCode = 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC {ex.StatusCode}: {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
