using System.Globalization;
using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Library.Transfers;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length != 2 || !int.TryParse(
    args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var copyCount))
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- <mã đầu sách> <số bản sách>");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new BookTransfers.BookTransfersClient(channel);

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest { BookCode = args[0], CopyCount = copyCount },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketCode}");
    return 0;
}
catch (RpcException exception)
{
    var message = exception.StatusCode switch
    {
        StatusCode.DeadlineExceeded => "Hết thời hạn chờ phản hồi (3 giây).",
        StatusCode.InvalidArgument => $"Dữ liệu không hợp lệ: {exception.Status.Detail}",
        _ => $"Lỗi gRPC ({exception.StatusCode}): {exception.Status.Detail}"
    };

    Console.Error.WriteLine(message);
    return 1;
}
