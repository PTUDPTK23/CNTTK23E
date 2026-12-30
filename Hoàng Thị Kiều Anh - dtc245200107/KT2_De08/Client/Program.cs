using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Materials.Grpc;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length < 2 || !int.TryParse(args[1], out var quantity))
{
    Console.WriteLine("Cách dùng: dotnet run --project Client -- <ma_mat_hang> <so_luong> [server_url]");
    Console.WriteLine("Ví dụ:     dotnet run --project Client -- VT001 10");
    return 1;
}

var itemCode = args[0];
var serverUrl = args.Length >= 3 ? args[2] : "http://localhost:60813";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new MaterialService.MaterialServiceClient(channel);

var request = new IssueMaterialsRequest
{
    ItemCode = itemCode,
    Quantity = quantity
};

try
{
    var reply = await client.IssueMaterialsAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Cấp vật tư thành công! Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn (DeadlineExceeded): Quá thời gian chờ 3 giây khi gọi dịch vụ gRPC.");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}
