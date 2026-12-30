using Grpc.Core;
using Grpc.Net.Client;
using MaterialsApp;

string itemCode;
int quantity;

if (args.Length >= 2)
{
    itemCode = args[0];
    if (!int.TryParse(args[1], out quantity))
    {
        Console.WriteLine("So luong phai la mot so nguyen.");
        return;
    }
}
else
{
    Console.Write("Nhap ma mat hang: ");
    itemCode = Console.ReadLine() ?? string.Empty;
    Console.Write("Nhap so luong: ");
    if (!int.TryParse(Console.ReadLine(), out quantity))
    {
        Console.WriteLine("So luong phai la mot so nguyen.");
        return;
    }
}

using var channel = GrpcChannel.ForAddress("http://localhost:5051");
var client = new MaterialService.MaterialServiceClient(channel);

try
{
    // Yêu cầu 9: Đặt deadline 3 giây cho lời gọi
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest
        {
            ItemCode = itemCode,
            Quantity = quantity
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Lap phieu thanh cong! Ma phieu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("[Loi het han] Yeu cau vuot qua thoi gian cho (3 giay).");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"[Loi du lieu InvalidArgument] {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"[Loi gRPC] {ex.StatusCode}: {ex.Status.Detail}");
}