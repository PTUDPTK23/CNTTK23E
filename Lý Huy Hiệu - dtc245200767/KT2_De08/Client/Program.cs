using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WorkshopMaterials.Grpc;

Console.OutputEncoding = Encoding.UTF8;

// 1. Lấy mã mặt hàng và số lượng từ args (fallback nhập tay nếu thiếu đối số)
string? itemCode;
string? quantityText;

if (args.Length >= 2)
{
    itemCode = args[0];
    quantityText = args[1];
}
else
{
    Console.Write("Nhập mã mặt hàng: ");
    itemCode = Console.ReadLine();

    Console.Write("Nhập số lượng: ");
    quantityText = Console.ReadLine();
}

if (!int.TryParse(quantityText, out var quantity))
{
    Console.WriteLine($"[LỖI ĐẦU VÀO] Số lượng không phải số nguyên hợp lệ: '{quantityText}'.");
    return 1;
}

// 2. Tạo kênh gRPC và client stub (không chặn validate nghiệp vụ ở client để Server kiểm tra)
var serverUrl = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5000";
using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new MaterialService.MaterialServiceClient(channel);

var request = new IssueMaterialsRequest
{
    ItemCode = itemCode ?? string.Empty,
    Quantity = quantity
};

try
{
    // 3. Gọi IssueMaterials với deadline 3 giây
    var reply = await client.IssueMaterialsAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Cấp vật tư thành công! Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    // Phân biệt rõ lỗi hết thời gian chờ (DeadlineExceeded)
    Console.WriteLine($"[LỖI HẾT HẠN] Quá thời gian chờ 3 giây khi gọi IssueMaterials. Chi tiết: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    // Phân biệt rõ lỗi dữ liệu không hợp lệ (InvalidArgument)
    Console.WriteLine($"[LỖI DỮ LIỆU] Yêu cầu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.WriteLine($"[LỖI gRPC] {ex.StatusCode}: {ex.Status.Detail}");
    return 4;
}
