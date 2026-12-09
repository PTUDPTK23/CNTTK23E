using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
var submissionId = 1001;
var assignmentId = 1;
var studentId = "SV001";
var answerText = "gRPC dung hop dong .proto de tao client stub va server stub.";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);

var req = new GradeSubmissionRequest
{
    SubmissionId = submissionId,
    AssignmentId = assignmentId,
    StudentId = studentId,
    AnswerText = answerText
};

Console.WriteLine($"Ket noi toi {gradingUrl} va goi GradeSubmission...");

try
{
    var reply = await client.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Ket qua: SubmissionId={reply.SubmissionId}, Score={reply.Score}, Grader={reply.Grader}");
    Console.WriteLine($"Feedback: {reply.Feedback}");

    var reqJsonObj = new
    {
        submissionId = req.SubmissionId,
        assignmentId = req.AssignmentId,
        studentId = req.StudentId,
        answerText = req.AnswerText
    };

    var replyJsonObj = new
    {
        submissionId = reply.SubmissionId,
        score = reply.Score,
        feedback = reply.Feedback,
        grader = reply.Grader
    };

    var reqJsonBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(reqJsonObj));
    var replyJsonBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(replyJsonObj));
    var totalJsonBytes = reqJsonBytes + replyJsonBytes;

    var reqPbBytes = req.CalculateSize() + 5;
    var replyPbBytes = reply.CalculateSize() + 5;
    var totalPbBytes = reqPbBytes + replyPbBytes;

    var hexBytes = Convert.ToHexString(req.ToByteArray());

    Console.WriteLine();
    Console.WriteLine("(3) So kich thuoc noi dung goi tin");
    Console.WriteLine($"Yeu cau  : JSON {reqJsonBytes,3} | Protobuf {reqPbBytes,3}");
    Console.WriteLine($"Phan hoi : JSON {replyJsonBytes,3} | Protobuf {replyPbBytes,3}");
    Console.WriteLine($"Tong     : JSON {totalJsonBytes,3} | Protobuf {totalPbBytes,3}");
    Console.WriteLine($"Protobuf (hex): {hexBytes}");

    Console.WriteLine();
    Console.WriteLine($"Kiem tra GetSubmissionHistory cho {studentId}...");
    var history = await client.GetSubmissionHistoryAsync(
        new HistoryRequest { StudentId = studentId },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Tong so ban ghi cua {history.StudentId}: {history.Records.Count}");
    foreach (var rec in history.Records)
    {
        Console.WriteLine($" - Bai {rec.SubmissionId} (Mon {rec.AssignmentId}): {rec.Score} diem | luc {rec.GradedAt} | {rec.Feedback}");
    }

    try
    {
        await client.GetSubmissionHistoryAsync(
            new HistoryRequest { StudentId = "   " },
            deadline: DateTime.UtcNow.AddSeconds(3));
    }
    catch (RpcException ex)
    {
        Console.WriteLine($"Loi du kien khi student_id rong: {ex.StatusCode} - {ex.Status.Detail}");
    }
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}
