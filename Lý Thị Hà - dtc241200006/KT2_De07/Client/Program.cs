using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfer.Contracts;

Console.OutputEncoding = Encoding.UTF8;

string bookCode;
int copies;

if (args.Length >= 2)
{
    bookCode = args[0];
    if (!int.TryParse(args[1], out copies))
    {
        Console.Error.WriteLine($"[Lỗi tham số] Số bản sách '{args[1]}' không phải là số nguyên hợp lệ.");
        return 1;
    }
}
else if (args.Length == 1)
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- <MaDauSach> <SoBanSach>");
    return 1;
}
else
{
    Console.Write("Nhập mã đầu sách: ");
    bookCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bản sách: ");
    var copiesInput = Console.ReadLine();
    if (!int.TryParse(copiesInput, out copies))
    {
        Console.Error.WriteLine($"[Lỗi nhập liệu] '{copiesInput}' không phải là số nguyên hợp lệ.");
        return 1;
    }
}

var serverUrl = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5001";
const int deadlineSeconds = 3;

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new LibraryTransferService.LibraryTransferServiceClient(channel);

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookCode = bookCode,
            Copies = copies
        },
        deadline: DateTime.UtcNow.AddSeconds(deadlineSeconds));

    Console.WriteLine($"Tạo phiếu điều chuyển thành công! Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? string.Empty : $" ({ex.Status.Detail})";
    Console.Error.WriteLine($"[Lỗi hết hạn - DeadlineExceeded] Lời gọi vượt quá thời gian chờ {deadlineSeconds} giây.{detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"[Lỗi dữ liệu - InvalidArgument] Dữ liệu gửi lên không hợp lệ: {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"[Lỗi gRPC - {ex.StatusCode}] {ex.Status.Detail}");
    return 4;
}
