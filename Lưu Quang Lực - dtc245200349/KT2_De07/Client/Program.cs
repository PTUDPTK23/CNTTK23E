using Grpc.Core;
using Grpc.Net.Client;
using Library;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine("Máy khách");
if (args.Length != 2 || !int.TryParse(args[1], out int copies))
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- SACH01 3");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5077");
var client = new BookTransfer.BookTransferClient(channel);
try
{
    var reply = await client.TransferBooksAsync(
        new TransferRequest { BookCode = args[0], Copies = copies },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex)
{
    var message = ex.StatusCode switch
    {
        StatusCode.DeadlineExceeded => "Hết thời gian chờ 3 giây. Kiểm tra phiếu trước khi gửi lại.",
        StatusCode.InvalidArgument => "Dữ liệu không hợp lệ. " + ex.Status.Detail,
        _ => ex.Status.Detail
    };
    Console.Error.WriteLine($"{ex.StatusCode}: {message}");
    return 2;
}
