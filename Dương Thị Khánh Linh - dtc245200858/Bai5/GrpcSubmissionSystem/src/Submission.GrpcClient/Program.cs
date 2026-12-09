using EduSubmit.Grpc;
using Grpc.Net.Client;
using System.Text.Json;

// Ket noi truc tiep den Grading.GrpcService
using var channel = GrpcChannel.ForAddress("http://localhost:5101");

var client = new GradingService.GradingServiceClient(channel);

// Tao yeu cau cham bai
var request = new GradeSubmissionRequest
{
    SubmissionId = 1002,
    AssignmentId = 1,
    StudentId = "SV004",
    AnswerText = "Day la bai nop duoc gui truc tiep bang gRPC."
};

// Goi dich vu cham diem
var reply = await client.GradeSubmissionAsync(request);

Console.WriteLine("=== KET QUA CHAM BAI QUA GRPC ===");
Console.WriteLine($"Ma bai nop: {reply.SubmissionId}");
Console.WriteLine($"Diem: {reply.Score}");
Console.WriteLine($"Nhan xet: {reply.Feedback}");
Console.WriteLine($"Nguoi cham: {reply.Grader}");

// So sanh kich thuoc du lieu JSON va Protobuf
var json = JsonSerializer.Serialize(request);
var jsonBytes = System.Text.Encoding.UTF8.GetByteCount(json);
var protobufBytes = request.CalculateSize();

Console.WriteLine();
Console.WriteLine("=== SO SANH KICH THUOC REQUEST ===");
Console.WriteLine($"JSON: {jsonBytes} bytes");
Console.WriteLine($"Protobuf: {protobufBytes} bytes");