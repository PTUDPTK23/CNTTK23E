// Sinh viên: Nguyễn Doãn Thành Long - MSSV: dtc245200327 - Mã đề 08
using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Workshop.Grpc;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length != 2 || !int.TryParse(args[1], out var quantity))
{
    Console.WriteLine("Cách dùng: dotnet run --project Client -- <mã mặt hàng> <số lượng nguyên>");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5001");
var client = new WorkshopMaterials.WorkshopMaterialsClient(channel);

try
{
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest { ItemCode = args[0], Quantity = quantity },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn: máy chủ không trả lời trong 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC khác ({ex.StatusCode}): {ex.Status.Detail}");
}
return 1;
