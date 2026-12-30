using Grpc.Core;
using Grpc.Net.Client;
using Library.Grpc;

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args.Length < 2 || !int.TryParse(args[1], out var copies))
{
    Console.WriteLine("Cach dung: Client <MaDauSach> <SoBanSach>");
    return 1;
}

var bookCode = args[0];

using var channel = GrpcChannel.ForAddress("http://localhost:5051");
var client = new LibraryTransfer.LibraryTransferClient(channel);

Console.WriteLine($"[Client] Gui yeu cau: BookCode='{bookCode}', Copies={copies} (Deadline: 3 giay)");

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookCode = bookCode,
            Copies = copies
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Ma phieu: {reply.TransferId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Loi [DeadlineExceeded]: Het thoi han cho 3 giay khi goi TransferBooks. ({ex.Status.Detail})");
    return 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Loi [InvalidArgument]: Du lieu dau vao khong hop le. Chi tiet: {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC [{ex.StatusCode}]: {ex.Status.Detail}");
    return 1;
}
