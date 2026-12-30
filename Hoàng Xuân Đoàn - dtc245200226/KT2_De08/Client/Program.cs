using Grpc.Core;
using Grpc.Net.Client;
using Workshop;

if (args.Length != 2 || !int.TryParse(args[1], out var quantity))
{
    Console.Error.WriteLine("Cách dùng: Client <mã-mặt-hàng> <số-lượng>");
    return 1;
}

using var channel = GrpcChannel.ForAddress(
    Environment.GetEnvironmentVariable("GRPC_ADDRESS") ?? "http://localhost:5000");
var client = new Materials.MaterialsClient(channel);

try
{
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest { ItemCode = args[0], Quantity = quantity },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("Lỗi: yêu cầu đã hết thời gian chờ (3 giây).");
    return 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu: {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 1;
}

return 0;
