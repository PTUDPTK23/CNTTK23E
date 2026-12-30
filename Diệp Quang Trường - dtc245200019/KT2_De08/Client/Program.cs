using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WorkshopMaterials.Contracts;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var serverAddress = Environment.GetEnvironmentVariable("MATERIAL_SERVER_URL") ?? "http://localhost:5000";

string itemCode;
int quantity;

// Yêu cầu 3: Nhận mã mặt hàng và số lượng từ dòng lệnh (hoặc nhập trực tiếp nếu chưa truyền tham số)
if (args.Length >= 2)
{
    itemCode = args[0];
    if (!int.TryParse(args[1], out quantity))
    {
        Console.Error.WriteLine("Lỗi: Số lượng (tham số thứ 2) phải là số nguyên.");
        return 1;
    }
}
else
{
    Console.Write("Nhập mã mặt hàng: ");
    itemCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số lượng cần cấp: ");
    var quantityInput = Console.ReadLine();
    if (!int.TryParse(quantityInput, out quantity))
    {
        Console.Error.WriteLine("Lỗi: Số lượng phải là số nguyên.");
        return 1;
    }
}

using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new MaterialService.MaterialServiceClient(channel);

try
{
    // Yêu cầu 9 (Nâng cao): Đặt deadline 3 giây cho lời gọi gRPC
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest
        {
            ItemCode = itemCode,
            Quantity = quantity
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Lập phiếu thành công! Mã phiếu cấp vật tư: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"[LỖI HẾT HẠN - DeadlineExceeded] Quá thời gian chờ 3 giây khi gọi dịch vụ: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"[LỖI DỮ LIỆU - InvalidArgument] Dữ liệu đầu vào không hợp lệ: {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"[LỖI gRPC - {ex.StatusCode}] {ex.Status.Detail}");
    return 4;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"[LỖI HỆ THỐNG] {ex.Message}");
    return 99;
}
