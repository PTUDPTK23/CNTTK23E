using Grpc.Core;
using Grpc.Net.Client;
using LibraryTransfer.Grpc;

string bookCode;
int copies;

if (args.Length >= 2)
{
    bookCode = args[0];
    if (!int.TryParse(args[1], out copies))
    {
        Console.WriteLine("Số bản sách phải là số nguyên.");
        return;
    }
}
else
{
    Console.Write("Nhập mã đầu sách: ");
    bookCode = Console.ReadLine() ?? "";
    Console.Write("Nhập số bản sách: ");
    if (!int.TryParse(Console.ReadLine(), out copies))
    {
        Console.WriteLine("Số bản sách phải là số nguyên.");
        return;
    }
}

// Thay port 5000 đúng theo port thực tế khi chạy Server
using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new BookTransfer.BookTransferClient(channel);

try
{
    // Yêu cầu 9: Đặt deadline 3 giây cho lời gọi
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookCode = bookCode,
            Copies = copies
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Điều chuyển thành công! Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn (DeadlineExceeded): Dịch vụ không phản hồi trong vòng 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}