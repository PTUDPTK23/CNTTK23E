using Grpc.Core;
using Grpc.Net.Client;
using Workshop;

if (args.Length != 2 || !int.TryParse(args[1], out int quantity))
{
    Console.WriteLine("Cách dùng: dotnet run --project Client -- <mã mặt hàng> <số lượng>");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5088");
var client = new MaterialService.MaterialServiceClient(channel);
try
{
    var reply = await client.IssueMaterialsAsync(new IssueRequest
    {
        ItemCode = args[0],
        Quantity = quantity
    }, deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex)
{
    Console.WriteLine(ex.StatusCode switch
    {
        StatusCode.DeadlineExceeded => "DeadlineExceeded: Hết thời gian chờ sau 3 giây.",
        StatusCode.InvalidArgument => $"InvalidArgument: {ex.Status.Detail}",
        _ => $"{ex.StatusCode}: {ex.Status.Detail}"
    });
    return 1;
}
