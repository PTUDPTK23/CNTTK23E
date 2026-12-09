using Grpc.Core;
using CalcGrpc;
using Grpc.Net.Client;

var serverUrl = args.Length > 0
    ? args[0]
    : "http://localhost:5200";

using var channel = GrpcChannel.ForAddress(serverUrl);

var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Ket noi den: {serverUrl}");

var add = await client.AddAsync(
    new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {add.Result}");

var subtract = await client.SubtractAsync(
    new CalcRequest { A = 10, B = 3 });
Console.WriteLine($"Subtract(10, 3) = {subtract.Result}");

var multiply = await client.MultiplyAsync(
    new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {multiply.Result}");

var divide = await client.DivideAsync(
    new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {divide.Result}");
try
{
    await client.DivideAsync(
        new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine(
        $"Chia cho 0: {ex.StatusCode} - {ex.Status.Detail}");
}
try
{
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex)
    when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Qua han: {ex.StatusCode}");
}
using var cts = new CancellationTokenSource();
cts.Cancel();

try
{
    await client.AddAsync(
        new CalcRequest { A = 3, B = 4 },
        cancellationToken: cts.Token);
}
catch (RpcException ex)
    when (ex.StatusCode == StatusCode.Cancelled)
{
    Console.WriteLine($"Da huy: {ex.StatusCode}");
}
Console.WriteLine("\nServer streaming: bang cuu chuong 7");

using (var call = client.MultiplicationTable(
    new TableRequest { Number = 7, DelayMs = 200 }))
{
    await foreach (var row in call.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"Nhan dong {row.Step}: {row.Line}");
    }
}

Console.WriteLine("\nThu luong voi deadline 700 ms");

var received = 0;

try
{
    using var call = client.MultiplicationTable(
        new TableRequest { Number = 9, DelayMs = 200 },
        deadline: DateTime.UtcNow.AddMilliseconds(700));

    await foreach (var row in call.ResponseStream.ReadAllAsync())
    {
        received++;
        Console.WriteLine($"Nhan dong {row.Step}: {row.Line}");
    }
}
catch (RpcException ex)
    when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine(
        $"Loi RPC: {ex.StatusCode} sau {received} dong");
}