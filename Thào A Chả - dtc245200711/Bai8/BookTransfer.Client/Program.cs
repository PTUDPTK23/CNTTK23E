using System.Text;
using BookTransfer.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

string bookCode;
int quantity;

if (args.Length >= 2)
{
    bookCode = args[0];
    if (!int.TryParse(args[1], out quantity))
    {
        Console.Error.WriteLine("Số bản sách phải là một số nguyên.");
        return 1;
    }
}
else
{
    Console.Write("Nhập mã đầu sách: ");
    bookCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bản sách: ");
    var quantityInput = Console.ReadLine();
    if (!int.TryParse(quantityInput, out quantity))
    {
        Console.Error.WriteLine("Số bản sách phải là một số nguyên.");
        return 1;
    }
}

var serverAddress = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5289";

using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new BookTransferService.BookTransferServiceClient(channel);

var request = new TransferBooksRequest
{
    BookCode = bookCode,
    Quantity = quantity
};

const int DeadlineSeconds = 3;

try
{
    // Yêu cầu 9: Đặt deadline 3 giây cho lời gọi gRPC
    var reply = await client.TransferBooksAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(DeadlineSeconds));

    // Yêu cầu 3: Hiển thị mã phiếu nhận được
    Console.WriteLine($"Điều chuyển thành công! Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"[LỖI HẾT HẠN] Lời gọi gRPC đã vượt quá deadline {DeadlineSeconds} giây: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"[LỖI DỮ LIỆU] Dữ liệu đầu vào không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"[LỖI gRPC] Không thể hoàn tất yêu cầu ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}
