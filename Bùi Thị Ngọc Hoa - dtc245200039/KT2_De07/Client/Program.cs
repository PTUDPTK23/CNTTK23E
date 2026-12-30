using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfer.Grpc;

// Kiểm tra đúng cổng trong Server/Properties/launchSettings.json
const string ServerAddress = "http://localhost:5000";

Console.Write("Nhap ma dau sach: ");
string bookId = Console.ReadLine() ?? "";

Console.Write("Nhap so ban sach: ");
if (!int.TryParse(Console.ReadLine(), out int copies))
{
    copies = 0;
}

using var channel = GrpcChannel.ForAddress(ServerAddress);
var client = new LibraryTransferService.LibraryTransferServiceClient(channel);

try
{
    var deadline = DateTime.UtcNow.AddSeconds(3);

    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookId = bookId,
            Copies = copies
        },
        deadline: deadline);

    Console.WriteLine($"Gui yeu cau thanh cong! Ma phieu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("LOI: Qua thoi gian cho (Deadline 3 giay da het han).");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"LOI DU LIEU (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"LOI gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}