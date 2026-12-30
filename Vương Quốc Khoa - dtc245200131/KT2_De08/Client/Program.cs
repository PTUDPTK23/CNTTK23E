using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WorkshopMaterials.Grpc;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

string itemCode;
int quantity;
var serverAddress = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5000";

if (args.Length >= 2)
{
    itemCode = args[0];
    if (!int.TryParse(args[1], out quantity))
    {
        Console.Error.WriteLine($"Lỗi: Số lượng '{args[1]}' không phải là số nguyên hợp lệ.");
        Console.Error.WriteLine("Cách dùng: Client <mã_mặt_hàng> <số_lượng> [địa_chỉ_server]");
        return 1;
    }

    if (args.Length >= 3 && !string.IsNullOrWhiteSpace(args[2]))
    {
        serverAddress = args[2];
    }
}
else if (args.Length == 0)
{
    Console.Write("Nhập mã mặt hàng: ");
    itemCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số lượng: ");
    var quantityInput = Console.ReadLine();
    if (!int.TryParse(quantityInput, out quantity))
    {
        Console.Error.WriteLine("Lỗi: Số lượng phải là một số nguyên hợp lệ.");
        return 1;
    }
}
else
{
    Console.Error.WriteLine("Cách dùng: Client <mã_mặt_hàng> <số_lượng> [địa_chỉ_server]");
    return 1;
}

using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new MaterialService.MaterialServiceClient(channel);

try
{
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest
        {
            ItemCode = itemCode,
            Quantity = quantity
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Lập phiếu lĩnh vật tư thành công. Mã phiếu: {reply.SlipId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? string.Empty : $" Chi tiết: {ex.Status.Detail}";
    Console.Error.WriteLine($"Lỗi hết hạn (DeadlineExceeded): Yêu cầu vượt quá thời gian chờ 3 giây.{detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gọi dịch vụ gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}
