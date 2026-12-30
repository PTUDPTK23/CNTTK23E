using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Test02Starter.Grpc;

Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

var serverAddress = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5057";
var positionalArgs = new List<string>();

for (int i = 0; i < args.Length; i++)
{
    if (string.Equals(args[i], "--url", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        serverAddress = args[++i];
        continue;
    }

    positionalArgs.Add(args[i]);
}

string bookId;
if (positionalArgs.Count >= 1)
{
    bookId = positionalArgs[0];
}
else
{
    Console.Write("Nhập mã đầu sách (bookId): ");
    bookId = (Console.ReadLine() ?? string.Empty).TrimStart('\uFEFF');
}

string quantityInput;
if (positionalArgs.Count >= 2)
{
    quantityInput = positionalArgs[1];
}
else
{
    Console.Write("Nhập số bản sách (quantity): ");
    quantityInput = (Console.ReadLine() ?? string.Empty).TrimStart('\uFEFF');
}

if (!int.TryParse(quantityInput.Trim(), out int quantity))
{
    Console.WriteLine("[LỖI] Số bản sách phải là một số nguyên hợp lệ.");
    return;
}

using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new Transfer.TransferClient(channel);

var request = new TransferBooksRequest
{
    BookId = bookId,
    Quantity = quantity
};

try
{
    var deadline = DateTime.UtcNow.AddSeconds(3);
    var reply = await client.TransferBooksAsync(request, deadline: deadline);

    Console.WriteLine($"Điều chuyển sách thành công!");
    Console.WriteLine($"Mã phiếu (TicketId): {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? string.Empty : $" Chi tiết: {ex.Status.Detail}";
    Console.WriteLine($"[LỖI - HẾT THỜI GIAN CHỜ] Yêu cầu vượt quá thời hạn 3 giây (DeadlineExceeded).{detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? string.Empty : $" Chi tiết: {ex.Status.Detail}";
    Console.WriteLine($"[LỖI - DỮ LIỆU KHÔNG HỢP LỆ] Dữ liệu gửi lên không hợp lệ (InvalidArgument).{detail}");
}
catch (RpcException ex)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? string.Empty : $" Chi tiết: {ex.Status.Detail}";
    Console.WriteLine($"[LỖI gRPC] Mã lỗi: {ex.StatusCode}.{detail}");
}
catch (Exception ex)
{
    Console.WriteLine($"[LỖI HỆ THỐNG] {ex.Message}");
}
