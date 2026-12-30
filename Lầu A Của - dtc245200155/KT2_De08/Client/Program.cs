using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Workshop.Materials.Grpc;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

string itemCode;
int quantity;

if (args.Length == 2)
{
    itemCode = args[0];
    if (!int.TryParse(args[1], out quantity))
    {
        Console.WriteLine("Số lượng phải là một số nguyên.");
        return;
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
        Console.WriteLine("Số lượng phải là một số nguyên.");
        return;
    }
}
else
{
    Console.WriteLine("Cách dùng: dotnet run --project Client -- <ma_mat_hang> <so_luong>");
    return;
}

var serverAddress = Environment.GetEnvironmentVariable("SERVER_URL") ?? "http://localhost:5000";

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

    Console.WriteLine($"Mã phiếu nhận được: {reply.SlipId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn (DeadlineExceeded): Yêu cầu vượt quá thời hạn 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
