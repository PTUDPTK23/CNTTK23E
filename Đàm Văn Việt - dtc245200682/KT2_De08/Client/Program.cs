using Grpc.Core;
using Grpc.Net.Client;
using Materials;
Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args.Length != 2 || !int.TryParse(args[1], out int quantity))
{
    Console.WriteLine("Usage: dotnet run --project Client -- <item-code> <quantity>");
    Environment.ExitCode = 1;
    return;
}
using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new MaterialService.MaterialServiceClient(channel);
try
{
    var reply = await client.IssueMaterialsAsync(
        new IssueMaterialsRequest
        {
            ItemCode = args[0],
            Quantity = quantity
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"IssueId: {reply.IssueId}");
}
catch (RpcException ex) when (
    ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Hết thời gian chờ: lời gọi vượt quá 3 giây.");
    Environment.ExitCode = 1;
}
catch (RpcException ex) when (
    ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Dữ liệu không hợp lệ: {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
catch (RpcException ex)
{
    Console.WriteLine(
        $"Lỗi gRPC: {ex.StatusCode} - {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
