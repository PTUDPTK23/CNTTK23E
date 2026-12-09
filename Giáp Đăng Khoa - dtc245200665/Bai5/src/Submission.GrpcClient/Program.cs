using EduSubmit.Grpc;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);

var request = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = "gRPC dung hop dong .proto de tao client stub va server stub."
};

var reply = await client.GradeSubmissionAsync(request);
Console.WriteLine($"Submission {reply.SubmissionId}: score={reply.Score}, grader={reply.Grader}");

var history = await client.GetSubmissionHistoryAsync(
    new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"History for {history.StudentId}: {history.Records.Count} record(s)");
foreach (var record in history.Records)
{
    Console.WriteLine(
        $"{record.SubmissionId}: assignment={record.AssignmentId}, score={record.Score}, gradedAt={record.GradedAt}");
}
