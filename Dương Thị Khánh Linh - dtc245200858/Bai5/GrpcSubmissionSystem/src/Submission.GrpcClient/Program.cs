
using EduSubmit.Grpc;
using Grpc.Net.Client;
using System.Text.Json;

// Ket noi truc tiep den Grading.GrpcService
using var channel = GrpcChannel.ForAddress("http://localhost:5101");

var client = new GradingService.GradingServiceClient(channel);

// Tao yeu cau cham bai thu nhat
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

// Truy van lich su cham bai cua sinh vien
var historyRequest = new HistoryRequest
{
    StudentId = "SV004"
};

var historyReply = await client.GetSubmissionHistoryAsync(historyRequest);

Console.WriteLine();
Console.WriteLine("=== LICH SU CHAM BAI ===");
Console.WriteLine($"Ma sinh vien: {historyReply.StudentId}");
Console.WriteLine($"So bai da cham: {historyReply.Records.Count}");

foreach (var record in historyReply.Records)
{
    Console.WriteLine("------------------------------");
    Console.WriteLine($"Ma bai nop: {record.SubmissionId}");
    Console.WriteLine($"Ma bai tap: {record.AssignmentId}");
    Console.WriteLine($"Diem: {record.Score}");
    Console.WriteLine($"Nhan xet: {record.Feedback}");
    Console.WriteLine($"Thoi gian cham: {record.GradedAt}");
}
