using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WorkshopMaterials.Contracts;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

string itemCode;
string quantityText;

if (args.Length >= 2)
{
    itemCode = args[0];
    quantityText = args[1];
}
else
{
    Console.Write("Nhập mã mặt hàng: ");
    itemCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số lượng: ");
    quantityText = Console.ReadLine() ?? string.Empty;
}

if (!int.TryParse(quantityText, out var quantity))
{
    Console.Error.WriteLine($"Số lượng không phải là số nguyên'{quantityText}'.");
    return 1;
}

var serverAddress = Environment.GetEnvironmentVariable("SERVER_URL") ?? "http://localhost:5001";

using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new MaterialsService.MaterialsServiceClient(channel);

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

    Console.WriteLine($"Lập phiếu thành công, Mã phiếu: {reply.VoucherCode}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("Lỗi hết hạn: Quá thời gian chờ 3 giây khi gọi dịch vụ cấp vật tư.");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu: {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}
