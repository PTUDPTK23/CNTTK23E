using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Net.Client;

var gradingUrl = Environment.GetEnvironmentVariable("GradingUrl") ?? "http://localhost:5101";
var answer = "Distributed systems use gRPC internally for efficient service-to-service communication.";
var request = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 501,
    StudentId = "student-001",
    AnswerText = answer
};

using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);
var reply = await client.GradeSubmissionAsync(request, deadline: DateTime.UtcNow.AddSeconds(3));

var json = JsonSerializer.SerializeToUtf8Bytes(new
{
    submissionId = request.SubmissionId,
    assignmentId = request.AssignmentId,
    studentId = request.StudentId,
    answerText = request.AnswerText
});
var protobufFrameBytes = request.CalculateSize() + 5;
var ratio = protobufFrameBytes * 100d / json.Length;

Console.WriteLine($"Grade: {reply.Score}/10 — {reply.Feedback} ({reply.Grader})");
Console.WriteLine($"Same request payload: JSON {json.Length} B; Protobuf {request.CalculateSize()} B; gRPC framed estimate {protobufFrameBytes} B.");
Console.WriteLine($"Protobuf + 5-byte gRPC frame is {ratio:F1}% of JSON ({100 - ratio:F1}% smaller for this sample).");
Console.WriteLine("Payload size and call latency are different measurements; this comparison does not establish that gRPC is always faster.");
