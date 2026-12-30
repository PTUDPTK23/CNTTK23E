using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfers;

if (args.Length != 2 || !int.TryParse(args[1], out int quantity))
{
    Console.WriteLine("Tham so khong hop le");
    return;
}

using var channel =
    GrpcChannel.ForAddress("http://localhost:5000");

var client = new LibraryService.LibraryServiceClient(channel);

var request = new TransferBooksRequest
{
    BookId = args[0],
    Quantity = quantity
};

try
{
    // Cau 9: Dat deadline 3 giay
    var reply = await client.TransferBooksAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine("Ma phieu: " + reply.TicketId);
}
catch (RpcException ex)
{
    // Loi het thoi han
    if (ex.StatusCode == StatusCode.DeadlineExceeded)
    {
        Console.WriteLine("Loi: Het thoi han 3 giay");
    }

    // Loi du lieu
    else if (ex.StatusCode == StatusCode.InvalidArgument)
    {
        Console.WriteLine("Loi: Du lieu khong hop le");
    }

    // Cac loi khac
    else
    {
        Console.WriteLine("Loi gRPC: " + ex.Status.Detail);
    }
}