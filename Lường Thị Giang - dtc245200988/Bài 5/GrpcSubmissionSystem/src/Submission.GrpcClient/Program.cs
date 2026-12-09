using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = "http://localhost:5101";
var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req);

var reqPb = req.CalculateSize() + 5;
var reqJs = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));

var repPb = reply.CalculateSize() + 5;
var repJs = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));

Console.WriteLine($"Ket qua cham: SubmissionId={reply.SubmissionId}, Score={reply.Score}, Grader={reply.Grader}");
Console.WriteLine();
Console.WriteLine("(3) So kich thuoc noi dung goi tin");
Console.WriteLine($"Yeu cau  : JSON {reqJs,4} | Protobuf {reqPb,4}");
Console.WriteLine($"Phan hoi : JSON {repJs,4} | Protobuf {repPb,4}");
Console.WriteLine($"Tong     : JSON {reqJs + repJs,4} | Protobuf {reqPb + repPb,4}");
Console.WriteLine();
Console.WriteLine("Protobuf (hex):");
Console.WriteLine(BitConverter.ToString(req.ToByteArray()).Replace("-", ""));

Console.WriteLine();
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
var items = string.Join(" · ", history.Records.Select(r => $"bai {r.SubmissionId}: {r.Score} diem"));
Console.Write("BT1 - GetSubmissionHistory(SV001): " + items);

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex)
{
    Console.WriteLine($" · student_id rong -> {ex.StatusCode}");
}
