using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfers;

if (args.Length != 2 || string.IsNullOrWhiteSpace(args[0]) ||
    !int.TryParse(args[1], out var count) || count < 1)
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- <mã-đầu-sách> <số-lượng-dương>");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new LibraryTransferService.LibraryTransferServiceClient(channel);
try
{
    var reply = await client.TransferBooksAsync(new TransferBooksRequest
    {
        BookCode = args[0],
        Count = count
    }, deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine(reply.Ticket);
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("Hết thời gian chờ: dịch vụ không hoàn tất trong 3 giây.");
    Environment.ExitCode = 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Dữ liệu không hợp lệ: {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
