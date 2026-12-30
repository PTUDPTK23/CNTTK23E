using Grpc.Core;
using Grpc.Net.Client;
using Library.Grpc;

if (args.Length != 2 || !int.TryParse(args[1], out int quantity))
{
    Console.WriteLine(
        "Cách dùng: dotnet run --project Client -- <mã-đầu-sách> <số-bản>");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5077");

var client = new LibraryService.LibraryServiceClient(channel);

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookId = args[0],
            Quantity = quantity
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TransferId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Yêu cầu đã hết thời hạn chờ 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Dữ liệu không hợp lệ: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}