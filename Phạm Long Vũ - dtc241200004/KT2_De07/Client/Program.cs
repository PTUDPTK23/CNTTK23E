using BookTransfer.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

string bookCode;
string rawQuantity;
var serverUrl = "http://localhost:5200";

if (args.Length >= 2)
{
    bookCode = args[0];
    rawQuantity = args[1];
    if (args.Length >= 3) serverUrl = args[2];
}
else
{
    Console.Write("Nhap ma dau sach: ");
    bookCode = Console.ReadLine() ?? string.Empty;
    Console.Write("Nhap so ban sach: ");
    rawQuantity = Console.ReadLine() ?? string.Empty;
}

if (!int.TryParse(rawQuantity, out var quantity))
{
    Console.WriteLine($"So ban sach khong hop le: '{rawQuantity}'.");
    Environment.ExitCode = 1;
    return;
}
//Pham Long Vu
using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new BookTransferService.BookTransferServiceClient(channel);

try
{
    var reply = await client.TransferBooksAsync(new TransferBooksRequest
    {
        Sach = bookCode,
        SoBan = quantity
    });

    Console.WriteLine($"Da tao phieu dieu chuyen thanh cong. Ma phieu: {reply.MaPhieu}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC [{ex.StatusCode}]: {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
// dtc241200004
