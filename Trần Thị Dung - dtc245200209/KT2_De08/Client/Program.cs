using Grpc.Net.Client;
using Workshop;
using Grpc.Core;

Console.WriteLine("=== HE THONG CAP VAT TU ===");

Console.Write("Nhap ma mat hang: ");
string itemCode = Console.ReadLine() ?? "";

Console.Write("Nhap so luong: ");

if (!int.TryParse(Console.ReadLine(), out int quantity))
{
    Console.WriteLine("So luong khong hop le!");
    return;
}

using var channel = GrpcChannel.ForAddress(
    "http://127.0.0.1:5000");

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
        deadline: DateTime.UtcNow.AddSeconds(10));

    Console.WriteLine("Cap vat tu thanh cong!");
    Console.WriteLine("Ma phieu: " + reply.SlipCode);
}
catch (RpcException ex)
{
    Console.WriteLine("Loi gRPC: " + ex.Status.Detail);
}
catch (Exception ex)
{
    Console.WriteLine("Loi: " + ex.Message);
}