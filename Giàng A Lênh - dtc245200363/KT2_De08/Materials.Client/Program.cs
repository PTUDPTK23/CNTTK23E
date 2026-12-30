using Grpc.Core;
using Grpc.Net.Client;
using Materials.Contracts;

if (args.Length != 2)
{
    Console.WriteLine("Cách dùng: Materials.Client <MA_MAT_HANG> <SO_LUONG>");
    Console.WriteLine("Ví dụ: dotnet run --project Materials.Client -- VT001 20");
    return;
}

if (!int.TryParse(args[1], out var quantity))
{
    Console.WriteLine("Số lượng phải là số nguyên.");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new MaterialsService.MaterialsServiceClient(channel);

try
{
    var request = new IssueMaterialsRequest
    {
        ItemCode = args[0],
        Quantity = quantity
    };

    var reply = await client.IssueMaterialsAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Đã gửi phiếu thành công. Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi: Yêu cầu hết thời gian chờ (deadline 3 giây).");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
catch (Exception ex)
{
    Console.WriteLine($"Không thể kết nối dịch vụ: {ex.Message}");
}
