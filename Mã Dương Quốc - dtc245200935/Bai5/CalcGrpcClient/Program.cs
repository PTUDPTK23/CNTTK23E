using Grpc.Core;
using Grpc.Net.Client;
using CalcGrpc;

using var channel = GrpcChannel.ForAddress("http://localhost:5014");
var client = new Calculator.CalculatorClient(channel);

// 1. Gọi thử hàm cộng (Unary)
var reply = await client.AddAsync(new CalcRequest { Num1 = 15.5, Num2 = 10.2 });
Console.WriteLine($"[Client] Ket qua Add: {reply.Result}");

// 2. Gọi thử hàm StreamSqrt (Server Streaming)
Console.WriteLine("[Client] Bat dau nhan stream Sqrt:");
using var call = client.StreamSqrt(new SqrtRequest { Number = 25 });
await foreach (var response in call.ResponseStream.ReadAllAsync())
{
    Console.WriteLine($" -> Nhan duoc: {response.Result}");
}
