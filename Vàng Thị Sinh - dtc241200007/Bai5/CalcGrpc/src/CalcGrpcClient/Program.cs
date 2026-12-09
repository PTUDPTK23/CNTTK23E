using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.Length > 0 ? args[0] : "http://localhost:5200";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverUrl}.");

// 1. Unary cơ bản
var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

var mulReply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");

var divReply = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {divReply.Result}");

// 2. Lỗi chia cho 0 -> InvalidArgument
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Divide(10, 0) -> Loi RPC: {ex.StatusCode}");
    Console.WriteLine($"  - {ex.Status.Detail}");
}

// 3. Deadline quá khứ -> DeadlineExceeded
try
{
    await client.AddAsync(
        new CalcRequest { A = 5, B = 6 },
        deadline: DateTime.UtcNow.AddMilliseconds(-50));
}
catch (RpcException ex)
{
    Console.WriteLine($"Add voi deadline qua khu -> Loi RPC: {ex.StatusCode}");
}

// 4. Hủy lời gọi bằng CancellationToken -> Cancelled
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
catch (OperationCanceledException)
{
    Console.WriteLine("Add bi huy -> Loi RPC: Cancelled");
}

// 5. Server streaming bảng cửu chương 7
Console.WriteLine("\nServer streaming: bang cuu chuong 7");
using var call7 = client.MultiplicationTable(
    new TableRequest { Number = 7, DelayMs = 200 });

await foreach (var row in call7.ResponseStream.ReadAllAsync())
{
    Console.WriteLine($"  nhan dong {row.Step,2}: {row.Line}");
}

// 6. Server streaming bảng 9 có deadline 700ms (mỗi dòng 200ms)
Console.WriteLine("\nLuồng có deadline 700 ms, mỗi dòng 200 ms");
using var call9 = client.MultiplicationTable(
    new TableRequest { Number = 9, DelayMs = 200 },
    deadline: DateTime.UtcNow.AddMilliseconds(700));

var count9 = 0;
try
{
    await foreach (var row in call9.ResponseStream.ReadAllAsync())
    {
        count9++;
        Console.WriteLine($"nhan dong {row.Step,2}: {row.Line}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"  -> Loi RPC: DeadlineExceeded sau {count9} dong");
}
