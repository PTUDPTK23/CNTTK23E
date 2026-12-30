using Grpc.Core;
using Grpc.Net.Client;
using Workshop;

string itemCode;
string quantityInput;

if (args.Length >= 2)
{
    itemCode = args[0];
    quantityInput = args[1];
}
else
{
    Console.WriteLine("=== HE THONG CAP VAT TU ===");

    Console.Write("Nhap ma mat hang: ");
    itemCode = Console.ReadLine() ?? "";

    Console.Write("Nhap so luong: ");
    quantityInput = Console.ReadLine() ?? "";
}

if (!int.TryParse(quantityInput, out int quantity))
{
    Console.WriteLine("So luong khong hop le!");
    return;
}

using var channel = GrpcChannel.ForAddress("http://127.0.0.1:5000");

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

    Console.WriteLine("Cap vat tu thanh cong!");
    Console.WriteLine("Ma phieu: " + reply.SlipCode);
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Loi het han (DeadlineExceeded): Qua thoi gian cho 3 giay khi goi dich vu cap vat tu.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine("Loi du lieu khong hop le (InvalidArgument): " + ex.Status.Detail);
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
catch (Exception ex)
{
    Console.WriteLine("Loi: " + ex.Message);
}