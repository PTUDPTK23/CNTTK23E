using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
var answer = args.Length > 1
    ? args[1]
    : "gRPC dung hop dong .proto de tao client stub va server stub.";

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

Console.WriteLine("(1) Ket qua cham bai qua gRPC truc tiep");
Console.WriteLine($"SubmissionId : {reply.SubmissionId}");
Console.WriteLine($"Score        : {reply.Score}");
Console.WriteLine($"Feedback     : {reply.Feedback}");
Console.WriteLine($"Grader       : {reply.Grader}");
Console.WriteLine();

// do: 5 byte khung gRPC + noi dung Protobuf
var reqPb = req.CalculateSize() + 5;
var reqJs = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    req.SubmissionId,
    req.AssignmentId,
    req.StudentId,
    req.AnswerText
}));

var repPb = reply.CalculateSize() + 5;
var repJs = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    reply.SubmissionId,
    reply.Score,
    reply.Feedback,
    reply.Grader
}));

var totalJs = reqJs + repJs;
var totalPb = reqPb + repPb;

Console.WriteLine("(3) So kich thuoc noi dung goi tin");
Console.WriteLine($"Yeu cau  : JSON {reqJs,4} | Protobuf {reqPb,4}");
Console.WriteLine($"Phan hoi : JSON {repJs,4} | Protobuf {repPb,4}");
Console.WriteLine($"Tong     : JSON {totalJs,4} | Protobuf {totalPb,4}");
Console.WriteLine();

var hex = Convert.ToHexString(req.ToByteArray());
Console.WriteLine("Protobuf (hex):");
Console.WriteLine(hex);
