using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfer;

string bookId;
int copies;

if (args.Length >= 2)
{
    bookId = args[0];
    if (!int.TryParse(args[1], out copies))
    {
        Console.WriteLine("So ban sach phai la so nguyen.");
        return;
    }
}
else
{
    Console.Write("Nhap ma dau sach: ");
    bookId = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhap so ban sach: ");
    if (!int.TryParse(Console.ReadLine(), out copies))
    {
        Console.WriteLine("So ban sach phai la so nguyen.");
        return;
    }
}

var serverUrl = args.Length >= 3 ? args[2] : "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new LibraryTransferService.LibraryTransferServiceClient(channel);

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest { BookId = bookId, Copies = copies },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Dieu chuyen thanh cong! Ma phieu: {reply.ReceiptId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Loi het han (DeadlineExceeded - qua 3 giay): {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Loi du lieu (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
