using Grpc.Core;
using Grpc.Net.Client;
using Materials.Contracts;

Console.WriteLine("===== HE THONG CAP PHAT VAT TU =====");

Console.Write("Nhap ma mat hang: ");
string itemCode = Console.ReadLine() ?? "";

Console.Write("Nhap so luong: ");
string quantityText = Console.ReadLine() ?? "";

if (!int.TryParse(quantityText, out int quantity))
{
    Console.WriteLine("So luong phai la so nguyen.");
    return;
}

try
{
    // Cho phép HTTP/2 không mã hóa cho endpoint localhost của bài thực hành.
    AppContext.SetSwitch(
        "System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

    using var channel = GrpcChannel.ForAddress("http://localhost:5000");
    var client = new MaterialsService.MaterialsServiceClient(channel);

    var request = new IssueMaterialsRequest
    {
        ItemCode = itemCode,
        Quantity = quantity
    };

    // Câu 9: deadline đúng 3 giây.
    var reply = await client.IssueMaterialsAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine("--------------------------------");
    Console.WriteLine("Gui phieu linh vat tu thanh cong!");
    Console.WriteLine($"Ma phieu: {reply.MaterialSlipId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("LOI: Het thoi gian cho (deadline 3 giay).");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"LOI DU LIEU: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"LOI gRPC: {ex.StatusCode} - {ex.Status.Detail}");
}
catch (Exception ex)
{
    Console.WriteLine($"LOI: {ex.Message}");
}
