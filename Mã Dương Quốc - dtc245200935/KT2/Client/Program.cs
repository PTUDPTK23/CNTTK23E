using System.Diagnostics;
using Grpc.Core;
using Grpc.Net.Client;
using Test02Starter;

Console.WriteLine("=== Máy khách gửi yêu cầu vật tư ===");

var serverAddress = args.FirstOrDefault() ?? "http://localhost:5000";
using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new IssueService.IssueServiceClient(channel);

Console.Write("Mã máy: ");
var machineCode = Console.ReadLine()?.Trim() ?? string.Empty;

Console.Write("Số lượng: ");
var quantityText = Console.ReadLine();
if (!int.TryParse(quantityText, out var quantity))
{
    Console.WriteLine("Số lượng không hợp lệ.");
    return;
}

Console.Write("Tiêu đề (Enter để bỏ qua): ");
var title = Console.ReadLine()?.Trim() ?? string.Empty;

Console.Write("Mô tả (Enter để bỏ qua): ");
var description = Console.ReadLine()?.Trim() ?? string.Empty;

var request = new IssueRequest
{
    MachineCode = machineCode,
    Quantity = quantity,
    Title = title,
    Description = description,
    RequestedBy = Environment.UserName
};

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
var stopwatch = Stopwatch.StartNew();

try
{
    var reply = await client.IssueMaterialsAsync(request,
        deadline: DateTime.UtcNow.AddSeconds(3),
        cancellationToken: timeout.Token);

    Console.WriteLine($"Thành công - Ticket: {reply.TicketId}");
    Console.WriteLine($"Trạng thái: {reply.Status}");
    Console.WriteLine(reply.Message);
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Dữ liệu không hợp lệ: {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.Unavailable)
{
    Console.WriteLine($"Máy chủ hoặc RabbitMQ không khả dụng: {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lời gọi RPC vượt quá thời gian timeout 3 giây.");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi RPC ({ex.StatusCode}): {ex.Status.Detail}");
}
catch (OperationCanceledException)
{
    Console.WriteLine("Lời gọi RPC bị hủy do timeout 3 giây.");
}
finally
{
    stopwatch.Stop();
}
