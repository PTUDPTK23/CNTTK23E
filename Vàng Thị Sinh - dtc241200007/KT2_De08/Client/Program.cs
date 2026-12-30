using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Workshop.Materials.Grpc;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

string itemCode;
string quantityText;
var serverAddress = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5000";

if (args.Length >= 2)
{
    itemCode = args[0];
    quantityText = args[1];
    if (args.Length >= 3 && !string.IsNullOrWhiteSpace(args[2]))
    {
        serverAddress = args[2];
    }
}
else if (args.Length == 0)
{
    Console.Write("Nhập mã mặt hàng: ");
    itemCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số lượng cần cấp: ");
    quantityText = Console.ReadLine() ?? string.Empty;
}
else
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- <ma_mat_hang> <so_luong> [server_url]");
    Environment.ExitCode = 1;
    return;
}

if (!int.TryParse(quantityText, out var quantity))
{
    Console.Error.WriteLine($"Số lượng không hợp lệ (phải là số nguyên): '{quantityText}'.");
    Environment.ExitCode = 1;
    return;
}

using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new MaterialIssueService.MaterialIssueServiceClient(channel);

try
{
    var deadline = DateTime.UtcNow.AddSeconds(3);
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest
        {
            ItemCode = itemCode,
            Quantity = quantity
        },
        deadline: deadline);

    Console.WriteLine($"Lập phiếu thành công. Mã phiếu: {reply.VoucherId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? string.Empty : $" ({ex.Status.Detail})";
    Console.Error.WriteLine(
        $"[Lỗi hết hạn - DeadlineExceeded] Lời gọi gRPC vượt quá thời hạn 3 giây.{detail}");
    Environment.ExitCode = 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine(
        $"[Lỗi dữ liệu - InvalidArgument] Yêu cầu không hợp lệ: {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine(
        $"[Lỗi gRPC - {ex.StatusCode}] Không thể gọi dịch vụ: {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
