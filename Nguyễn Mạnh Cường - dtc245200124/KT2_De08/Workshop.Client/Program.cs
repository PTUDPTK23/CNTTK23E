using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Workshop.Contracts;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length < 2)
{
    Console.WriteLine("Cách dùng: dotnet run --project Workshop.Client -- <ma_mat_hang> <so_luong> [server_url]");
    Console.WriteLine("Ví dụ:     dotnet run --project Workshop.Client -- VT-01 10");
    return 1;
}

var itemCode = args[0];
if (!int.TryParse(args[1], out var quantity))
{
    Console.WriteLine("Số lượng phải là số nguyên.");
    return 1;
}

var serverUrl = args.Length >= 3 ? args[2] : "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new MaterialsService.MaterialsServiceClient(channel);

try
{
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest
        {
            ItemCode = itemCode,
            Quantity = quantity
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Lập phiếu thành công. Mã phiếu: {reply.TicketCode}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn (DeadlineExceeded): Dịch vụ không phản hồi trong 3 giây.");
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
