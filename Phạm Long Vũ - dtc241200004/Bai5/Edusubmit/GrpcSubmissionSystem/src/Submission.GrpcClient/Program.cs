using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req);

// Đo kích thước Protobuf (5 byte khung gRPC + nội dung Protobuf)
var pbReq = req.CalculateSize() + 5;
var pbReply = reply.CalculateSize() + 5;

// Đo kích thước JSON tương ứng
var jsReq = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));
var jsReply = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));

Console.WriteLine($"Ket qua tu gRPC: score={reply.Score}, grader={reply.Grader}");
Console.WriteLine("\nSo kich thuoc noi dung goi tin:");
Console.WriteLine($"Yeu cau : JSON {jsReq,3} B | Protobuf {pbReq,3} B");
Console.WriteLine($"Phan hoi: JSON {jsReply,3} B | Protobuf {pbReply,3} B");
Console.WriteLine($"Tong    : JSON {jsReq + jsReply,3} B | Protobuf {pbReq + pbReply,3} B");