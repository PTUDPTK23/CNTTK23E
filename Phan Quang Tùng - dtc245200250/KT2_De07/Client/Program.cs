using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Library.BookTransfer;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

string bookId;
string quantityInput;
var serverUrl = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5000";

if (args.Length >= 2)
{
    bookId = args[0];
    quantityInput = args[1];

    if (args.Length >= 3 && !string.IsNullOrWhiteSpace(args[2]))
    {
        serverUrl = args[2];
    }
}
else if (args.Length == 1)
{
    bookId = args[0];
    Console.Write("Nhập số bản sách: ");
    quantityInput = Console.ReadLine() ?? string.Empty;
}
else
{
    Console.Write("Nhập mã đầu sách: ");
    bookId = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bản sách: ");
    quantityInput = Console.ReadLine() ?? string.Empty;
}

if (!int.TryParse(quantityInput.Trim(), out var quantity))
{
    Console.Error.WriteLine("Số bản sách phải là một số nguyên hợp lệ.");
    Console.Error.WriteLine("Cách dùng: dotnet run -- <ma_dau_sach> <so_ban_sach> [server_url]");
    return 1;
}

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new BookTransferService.BookTransferServiceClient(channel);

try
{
    var deadline = DateTime.UtcNow.AddSeconds(3);
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookId = bookId,
            Quantity = quantity
        },
        deadline: deadline);

    Console.WriteLine($"Yêu cầu điều chuyển thành công. Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? string.Empty : $" ({ex.Status.Detail})";
    Console.Error.WriteLine($"[Lỗi hết hạn - DeadlineExceeded] Hết thời hạn 3 giây khi gọi dịch vụ{detail}.");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"[Lỗi dữ liệu - InvalidArgument] Dữ liệu gửi lên không hợp lệ: {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? ex.Message : ex.Status.Detail;
    Console.Error.WriteLine($"[Lỗi gRPC - {ex.StatusCode}] {detail}");
    return 3;
}
