
using Grpc.Core;
using Grpc.Net.Client;
using Library.Contracts;

Console.WriteLine("======================================");
Console.WriteLine("       LIBRARY TRANSFER CLIENT");
Console.WriteLine("======================================");

// Nhập mã đầu sách bằng bàn phím.
Console.Write("Nhập mã đầu sách: ");
string? bookCode = Console.ReadLine();

// Nhập số bản sách bằng bàn phím.
Console.Write("Nhập số bản sách cần điều chuyển: ");
string? quantityInput = Console.ReadLine();

// Kiểm tra số bản sách có hợp lệ về kiểu dữ liệu.
if (!int.TryParse(quantityInput, out int quantity))
{
    Console.WriteLine("Lỗi: Số bản sách phải là số nguyên.");
    return;
}

using var channel = GrpcChannel.ForAddress("https://localhost:5001");

var client = new LibraryService.LibraryServiceClient(channel);

try
{
    // Deadline 3 giây theo yêu cầu 9.
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookCode = bookCode ?? "",
            Quantity = quantity
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine();
    Console.WriteLine("======================================");
    Console.WriteLine("Gửi yêu cầu điều chuyển thành công!");
    Console.WriteLine($"Mã phiếu: {reply.TransferId}");
    Console.WriteLine("======================================");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi: Lời gọi gRPC đã hết thời hạn 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu InvalidArgument: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC: {ex.StatusCode} - {ex.Status.Detail}");
}
