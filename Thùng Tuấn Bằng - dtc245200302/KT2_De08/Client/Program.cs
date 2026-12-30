using Grpc.Core;
using Grpc.Net.Client;
using Materials.Contracts;

if (args.Length < 2 || !int.TryParse(args[1], out var quantity))
{
    Console.WriteLine("Cach dung: dotnet run --project Client -- <ma-mat-hang> <so-luong> [server-url]");
    Console.WriteLine("Vi du:     dotnet run --project Client -- THEP-01 25");
    return 1;
}

var itemCode = args[0];
var serverUrl = args.Length >= 3
    ? args[2]
    : Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new MaterialsService.MaterialsServiceClient(channel);

var request = new IssueMaterialsRequest
{
    ItemCode = itemCode,
    Quantity = quantity
};

try
{
    // Yeu cau 9: Dat deadline 3 giay cho loi goi
    var reply = await client.IssueMaterialsAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Lap phieu thanh cong! Ma phieu: {reply.SlipId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"[LOI HET HAN] Loi goi da vuot qua deadline 3 giay: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"[LOI DU LIEU KHONG HOP LE] {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"[LOI gRPC - {ex.StatusCode}] {ex.Status.Detail}");
    return 4;
}
