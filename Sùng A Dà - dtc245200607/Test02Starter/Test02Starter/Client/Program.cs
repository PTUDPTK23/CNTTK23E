using Grpc.Core;
using Grpc.Net.Client;
using Shared;

var address = args.Length > 0 ? args[0] : "http://localhost:5000";
using var channel = GrpcChannel.ForAddress(address);
var client = new Materials.MaterialsClient(channel);

Console.Write("Mã mặt hàng: ");
var itemCode = Console.ReadLine() ?? string.Empty;
Console.Write("Số lượng: ");
if (!int.TryParse(Console.ReadLine(), out var quantity))
{
    Console.WriteLine("Số lượng phải là số nguyên.");
    return;
}

try
{
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest { ItemCode = itemCode, Quantity = quantity },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu nhận: {reply.ReceiptCode}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn: máy chủ không phản hồi trong 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi RPC ({ex.StatusCode}): {ex.Status.Detail}");
}
