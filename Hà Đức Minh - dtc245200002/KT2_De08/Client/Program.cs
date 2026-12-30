using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using MaterialsContract;

Console.OutputEncoding = Encoding.UTF8;

string itemCode;
int quantity;

if (args.Length >= 2)
{
    itemCode = args[0];
    if (!int.TryParse(args[1], out quantity))
    {
        Console.Error.WriteLine("Số lượng phải là số nguyên.");
        Console.Error.WriteLine("Cách dùng: Client <ma_mat_hang> <so_luong>");
        return 1;
    }
}
else if (args.Length == 0)
{
    Console.Write("Nhập mã mặt hàng: ");
    itemCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số lượng: ");
    if (!int.TryParse(Console.ReadLine(), out quantity))
    {
        Console.Error.WriteLine("Số lượng phải là số nguyên.");
        return 1;
    }
}
else
{
    Console.Error.WriteLine("Thiếu tham số. Cách dùng: Client <ma_mat_hang> <so_luong>");
    return 1;
}

var serverAddress = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5000";
using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new MaterialService.MaterialServiceClient(channel);

try
{
    var request = new IssueMaterialsRequest
    {
        ItemCode = itemCode,
        Quantity = quantity
    };

    var reply = await client.IssueMaterialsAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu nhận được: {reply.SlipId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"Lỗi hết hạn (DeadlineExceeded): Quá thời gian chờ 3 giây. Chi tiết: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}
