
using Grpc.Net.Client;
using CalcGrpcService;

using var channel = GrpcChannel.ForAddress("http://localhost:5000");

var client = new Calculator.CalculatorClient(channel);

Console.WriteLine("===== CHUONG TRINH TINH TOAN gRPC =====");

Console.Write("Nhap so a: ");
double a = double.Parse(Console.ReadLine()!);

Console.Write("Nhap so b: ");
double b = double.Parse(Console.ReadLine()!);

var request = new CalcRequest
{
    A = a,
    B = b
};

var add = await client.AddAsync(request);
var sub = await client.SubtractAsync(request);
var mul = await client.MultiplyAsync(request);
var div = await client.DivideAsync(request);

Console.WriteLine($"Cong: {add.Result}");
Console.WriteLine($"Tru: {sub.Result}");
Console.WriteLine($"Nhan: {mul.Result}");
Console.WriteLine($"Chia: {div.Result}");
