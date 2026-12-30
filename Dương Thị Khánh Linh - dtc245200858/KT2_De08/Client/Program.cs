using Grpc.Core;
using Grpc.Net.Client;
using Workshop.Materials.Contracts;

string itemCode;
string quantityText;

if (args.Length >= 2)
{
    itemCode = args[0];
    quantityText = args[1];
}
else
{
    Console.Write("Mã mặt hàng: ");
    itemCode = Console.ReadLine() ?? string.Empty;
    Console.Write("Số lượng: ");
    quantityText = Console.ReadLine() ?? string.Empty;
}

if (!int.TryParse(quantityText, out var quantity))
{
    Console.Error.WriteLine("Số lượng phải là số nguyên.");
    return;
}

try
{
    using var channel = GrpcChannel.ForAddress("http://localhost:5001");
    var client = new MaterialsService.MaterialsServiceClient(channel);
    var reply = await client.IssueMaterialsAsync(new IssueMaterialsRequest
    {
        ItemCode = itemCode,
        Quantity = quantity
    }, deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu: {reply.TicketCode}");
}
catch (RpcException exception)
{
    if (exception.StatusCode == StatusCode.DeadlineExceeded)
    {
        Console.Error.WriteLine("Yêu cầu hết thời gian chờ sau 3 giây.");
    }
    else
    {
        Console.Error.WriteLine($"Lỗi gRPC ({exception.StatusCode}): {exception.Status.Detail}");
    }
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Không thể gọi gRPC server: {exception.Message}");
}
