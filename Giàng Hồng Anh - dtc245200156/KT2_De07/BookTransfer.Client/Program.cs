using System.Text;
using BookTransfer.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;

string bookCode;
string? quantityInput;

if (args.Length >= 2)
{
    bookCode = args[0];
    quantityInput = args[1];
}
else if (args.Length == 1)
{
    bookCode = args[0];
    Console.Write("Nhập số bản sách: ");
    quantityInput = Console.ReadLine();
}
else
{
    Console.Write("Nhập mã đầu sách: ");
    bookCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bản sách: ");
    quantityInput = Console.ReadLine();
}

if (!int.TryParse(quantityInput, out int quantity))
{
    Console.WriteLine("Lỗi dữ liệu: Số bản sách phải là một số nguyên hợp lệ.");
    return;
}

var serverAddress = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5090";
using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new LibraryService.LibraryServiceClient(channel);

try
{
    var request = new TransferRequest
    {
        BookCode = bookCode,
        Quantity = quantity
    };

    // Yêu cầu 9: Đặt deadline 3 giây cho lời gọi gRPC
    var reply = await client.TransferBooksAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Gửi yêu cầu điều chuyển thành công. Mã phiếu: {reply.SlipId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Lỗi hết hạn (DeadlineExceeded): Quá thời gian chờ 3 giây khi gọi dịch vụ. Chi tiết: {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
