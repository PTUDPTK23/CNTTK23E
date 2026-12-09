using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

const string sampleAnswer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = sampleAnswer
};

var reply = await grading.GradeSubmissionAsync(req);
var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
var reqJs = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new { submissionId = req.SubmissionId, assignmentId = req.AssignmentId, studentId = req.StudentId, answerText = req.AnswerText }, jsonOpts));
var reqPb = req.CalculateSize() + 5;

Console.WriteLine($"Yeu cau : JSON {reqJs} B | Protobuf {reqPb} B");
Console.WriteLine($"Protobuf (hex): {Convert.ToHexString(req.ToByteArray())}");
