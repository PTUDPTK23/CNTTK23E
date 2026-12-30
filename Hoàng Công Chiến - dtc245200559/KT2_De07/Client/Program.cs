using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfer;

if (args.Length < 2 || !int.TryParse(args[^1], out var bookCount))
{
    Console.Error.WriteLine("Cách dùng: Client <mã-đầu-sách> <số lượng>");
    return 2;
}

var bookId = string.Join(' ', args[..^1]);
var address = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(address);
var client = new LibraryTransferService.LibraryTransferServiceClient(channel);

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest { BookId = bookId, BookCount = bookCount },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Phiếu điều chuyển đã nhận: {reply.Receipt}");
    return 0;
}
catch (RpcException exception)
{
    var description = exception.StatusCode switch
    {
        StatusCode.DeadlineExceeded => "Yêu cầu hết thời hạn (3 giây).",
        StatusCode.InvalidArgument => $"Dữ liệu không hợp lệ: {exception.Status.Detail}",
        _ => $"Lỗi gRPC ({exception.StatusCode}): {exception.Status.Detail}"
    };
    Console.Error.WriteLine(description);
    return 1;
}
