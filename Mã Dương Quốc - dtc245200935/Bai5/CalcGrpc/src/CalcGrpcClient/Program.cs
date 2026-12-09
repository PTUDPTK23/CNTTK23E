using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.Length > 0 ? args[0] : "http://localhost:5200";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new Calculator.CalculatorClient(channel);

var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

var multiplyReply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {multiplyReply.Result}");

var divideReply = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {divideReply.Result}");

try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Divide(10, 0) -> Lỗi RPC: {ex.StatusCode}");
    Console.WriteLine($"  - {ex.Status.Detail}");
}

try
{
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Add với deadline quá khứ -> Lỗi RPC: {ex.StatusCode}");
}

using var cancellation = new CancellationTokenSource();
cancellation.Cancel();

try
{
    await client.AddAsync(
        new CalcRequest { A = 3, B = 4 },
        cancellationToken: cancellation.Token);
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
{
    Console.WriteLine($"Add bị hủy -> Lỗi RPC: {ex.StatusCode}");
}

Console.WriteLine("Server streaming: bảng cửu chương 7");
using var tableCall = client.MultiplicationTable(new TableRequest { Number = 7, DelayMs = 200 });
await foreach (var row in tableCall.ResponseStream.ReadAllAsync())
{
    Console.WriteLine(row.Line);
}

Console.WriteLine("Luồng có deadline 700 ms: bảng cửu chương 9");
var receivedRows = 0;
using var deadlineTableCall = client.MultiplicationTable(
    new TableRequest { Number = 9, DelayMs = 200 },
    deadline: DateTime.UtcNow.AddMilliseconds(700));

try
{
    await foreach (var row in deadlineTableCall.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine(row.Line);
        receivedRows++;
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"-> Lỗi RPC: {ex.StatusCode} sau {receivedRows} dòng");
}
