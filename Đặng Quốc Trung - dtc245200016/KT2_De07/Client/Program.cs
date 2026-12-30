using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfers;

if (args.Length != 2 || !int.TryParse(args[1], out int copies))
{
    Console.WriteLine("Cach dung: dotnet run --project Client -- <ma-dau-sach> <so-ban>");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5200");
var client = new BookTransfer.BookTransferClient(channel);

try
{
    var reply = await client.TransferBooksAsync(new TransferBooksRequest
    {
        BookCode = args[0],
        Copies = copies
    }, deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Ma phieu: {reply.TransferId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("DeadlineExceeded: Qua thoi han 3 giay.");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"InvalidArgument: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC {ex.StatusCode}: {ex.Status.Detail}");
    return 2;
}
