using Grpc.Core;
using Grpc.Net.Client;
using Workshop.Materials;

Console.OutputEncoding = System.Text.Encoding.UTF8;
var itemCode = args.Length > 0 ? args[0] : ReadValue("Mã mặt hàng: ");
var quantityText = args.Length > 1 ? args[1] : ReadValue("Số lượng: ");

if (!int.TryParse(quantityText, out var quantity))
{
    Console.Error.WriteLine("Số lượng phải là số nguyên.");
    return 1;
}

using var channel = GrpcChannel.ForAddress(
    Environment.GetEnvironmentVariable("MATERIALS_SERVER_URL") ?? "http://localhost:5000");
var client = new MaterialsService.MaterialsServiceClient(channel);

try
{
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest { ItemCode = itemCode, Quantity = quantity },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Đã tạo phiếu cấp vật tư: {reply.ReceiptId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Dữ liệu không hợp lệ: {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("Yêu cầu hết hạn sau 3 giây.");
    return 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 1;
}

static string ReadValue(string prompt)
{
    Console.Write(prompt);
    return Console.ReadLine() ?? string.Empty;
}
