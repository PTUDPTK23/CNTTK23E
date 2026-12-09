using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.FirstOrDefault() ?? "http://localhost:5200";
using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new Calculator.CalculatorClient(channel);
try
{
    Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverUrl}");
    Console.WriteLine($"Add(10, 20) = {(await client.AddAsync(new CalcRequest { A = 10, B = 20 })).Result}");
    Console.WriteLine($"Subtract(10, 3) = {(await client.SubtractAsync(new CalcRequest { A = 10, B = 3 })).Result}");
    Console.WriteLine($"Multiply(7, 8) = {(await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 })).Result}");
    Console.WriteLine($"Divide(100, 4) = {(await client.DivideAsync(new CalcRequest { A = 100, B = 4 })).Result}");
    try { await client.DivideAsync(new CalcRequest { A = 10, B = 0 }); }
    catch (RpcException ex) { Console.WriteLine($"Divide(10, 0) -> {ex.StatusCode}: {ex.Status.Detail}"); }
    Console.WriteLine($"Sqrt(16) = {(await client.SqrtAsync(new SqrtRequest { Value = 16 })).Result}");
    try { await client.SqrtAsync(new SqrtRequest { Value = -4 }); }
    catch (RpcException ex) { Console.WriteLine($"Sqrt(-4) -> {ex.StatusCode}: {ex.Status.Detail}"); }
    try { await client.AddAsync(new CalcRequest { A = 1, B = 2 }, deadline: DateTime.UtcNow.AddMilliseconds(-1)); }
    catch (RpcException ex) { Console.WriteLine($"Deadline test -> {ex.StatusCode}"); }
    using (var cts = new CancellationTokenSource())
    {
        cts.Cancel();
        try { await client.AddAsync(new CalcRequest { A = 3, B = 4 }, cancellationToken: cts.Token); }
        catch (RpcException ex) { Console.WriteLine($"Cancel test -> {ex.StatusCode}"); }
    }
    Console.WriteLine("Bang cuu chuong 7:");
    using (var call = client.MultiplicationTable(new TableRequest { Number = 7, DelayMs = 50 }))
        await foreach (var row in call.ResponseStream.ReadAllAsync()) Console.WriteLine(row.Line);
    Console.WriteLine("Countdown co deadline:");
    try
    {
        using var call = client.Countdown(new CountdownRequest { From = 5, DelayMs = 1000 }, deadline: DateTime.UtcNow.AddMilliseconds(2500));
        await foreach (var tick in call.ResponseStream.ReadAllAsync()) Console.WriteLine(tick.Value);
    }
    catch (RpcException ex) { Console.WriteLine($"Countdown stopped -> {ex.StatusCode}"); }
}
catch (RpcException ex) { Console.Error.WriteLine($"Loi RPC: {ex.StatusCode} - {ex.Status.Detail}"); Environment.ExitCode = 1; }
