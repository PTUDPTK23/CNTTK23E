using Grpc.Net.Client;
using Grpc.Core;
using WorkshopMaterials;

using var channel = GrpcChannel.ForAddress(
    "http://localhost:5000");

var client = new Materials.MaterialsClient(channel);

Console.WriteLine("===== CAP VAT TU =====");

Console.Write("Nhap ma mat hang: ");
string itemCode = Console.ReadLine() ?? "";

Console.Write("Nhap so luong: ");
string input = Console.ReadLine() ?? "";

if (!int.TryParse(input, out int quantity))
{
    Console.WriteLine("So luong khong hop le!");
    return;
}

try
{
    var request = new IssueRequest
    {
        ItemCode = itemCode,
        Quantity = quantity
    };

    // Deadline 3 giay
    var reply = await client.IssueMaterialsAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine("Cap vat tu thanh cong!");
    Console.WriteLine($"Ma phieu: {reply.TicketCode}");
}
catch (RpcException ex)
{
    if (ex.StatusCode == StatusCode.DeadlineExceeded)
    {
        Console.WriteLine("Loi: Yeu cau da het thoi gian cho 3 giay!");
    }
    else if (ex.StatusCode == StatusCode.InvalidArgument)
    {
        Console.WriteLine($"Loi du lieu: {ex.Status.Detail}");
    }
    else
    {
        Console.WriteLine($"Loi gRPC: {ex.StatusCode} - {ex.Status.Detail}");
    }
}


