using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverAddress = args.Length > 0 ? args[0] : "http://localhost:5200";
using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverAddress}.");

var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

var subtractReply = await client.SubtractAsync(new CalcRequest { A = 20, B = 10 });
Console.WriteLine($"Subtract(20, 10) = {subtractReply.Result}");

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
    Console.WriteLine($"Divide(10, 0) -> Loi RPC: {ex.StatusCode}");
    Console.WriteLine($"- {ex.Status.Detail}");
}

try
{
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Add voi deadline qua khu -> Loi RPC: DeadlineExceeded");
}

using var cts = new CancellationTokenSource();
cts.Cancel();
try
{
    await client.AddAsync(
        new CalcRequest { A = 3, B = 4 },
        cancellationToken: cts.Token);
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
{
    Console.WriteLine("Add bi huy -> Loi RPC: Cancelled");
}

var sqrtReply = await client.SqrtAsync(new SqrtRequest { Value = 16 });
Console.WriteLine($"Sqrt(16) = {sqrtReply.Result}");
try
{
    await client.SqrtAsync(new SqrtRequest { Value = -4 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Sqrt(-4) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

Console.WriteLine("Server streaming: bang cuu chuong 7");
try
{
    using var tableCall = client.MultiplicationTable(
        new TableRequest { Number = 7, DelayMs = 200 });
    await foreach (var row in tableCall.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"nhan dong {row.Step}: {row.Line}");
    }
}
catch (RpcException ex)
{
    Console.WriteLine($"MultiplicationTable -> Loi RPC: {ex.StatusCode}");
}

Console.WriteLine("Countdown voi deadline 2.5 giay:");
try
{
    using var countdownCall = client.Countdown(
        new CountdownRequest { From = 5 },
        deadline: DateTime.UtcNow.AddMilliseconds(2500));
    await foreach (var tick in countdownCall.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"Countdown: {tick.Value}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Countdown -> Loi RPC: DeadlineExceeded");
}
