using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Library.Contracts;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length != 2 || !int.TryParse(args[1], out var quantity))
{
    Console.WriteLine("Cách dùng: dotnet run --project Client -- <mã-đầu-sách> <số-bản-sách>");
    Environment.ExitCode = 1;
    return;
}
using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new LibraryService.LibraryServiceClient(channel);
try
{
    var reply = await client.TransferBooksAsync(new TransferBooksRequest
    {
        BookId = args[0],
        Quantity = quantity
    }, deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu: {reply.TransferId}");
}
catch (RpcException exception)
{
    Console.WriteLine(exception.StatusCode switch
    {
        StatusCode.DeadlineExceeded => "Hết thời hạn: lời gọi vượt quá deadline 3 giây.",
        StatusCode.InvalidArgument => $"Dữ liệu không hợp lệ: {exception.Status.Detail}",
        _ => $"Lỗi gRPC ({exception.StatusCode}): {exception.Status.Detail}"
    });
    Environment.ExitCode = 1;
}
