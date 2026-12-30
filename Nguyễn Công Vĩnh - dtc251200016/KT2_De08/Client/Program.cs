using Grpc.Core;
using Grpc.Net.Client;
using Workshop;

var itemCode = args[0];
var quantity = int.Parse(args[1]);

using var channel = GrpcChannel.ForAddress("http://localhost:5200");
var client = new Materials.MaterialsClient(channel);

try
{
    var reply = await client.IssueMaterialsAsync(
        new IssueRequest { ItemCode = itemCode, Quantity = quantity },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Quá 3 giây mà máy chủ chưa trả lời, vui lòng thử lại sau.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Dữ liệu không hợp lệ: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi khác khi gọi máy chủ: {ex.StatusCode}");
}