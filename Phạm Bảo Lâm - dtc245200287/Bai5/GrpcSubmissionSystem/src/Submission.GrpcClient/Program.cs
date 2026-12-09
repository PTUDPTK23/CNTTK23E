using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
var studentId = args.Length > 1 ? args[1] : "SV001";
var answerText = "gRPC dung hop dong proto de tao client stub va server stub.";
var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);
var request = new GradeSubmissionRequest
{
	SubmissionId = 2001,
	AssignmentId = 1,
	StudentId = studentId,
	AnswerText = answerText
};

try
{
	var reply = await client.GradeSubmissionAsync(
		request,
		deadline: DateTime.UtcNow.AddSeconds(3));

	Console.WriteLine($"GradeSubmission({studentId}) -> submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");

	var history = await client.GetSubmissionHistoryAsync(
		new HistoryRequest { StudentId = studentId },
		deadline: DateTime.UtcNow.AddSeconds(3));
	Console.WriteLine($"GetSubmissionHistory({studentId}) -> {history.Records.Count} record(s)");
	foreach (var record in history.Records)
	{
		Console.WriteLine($"  submissionId={record.SubmissionId}, assignmentId={record.AssignmentId}, score={record.Score}, gradedAt={record.GradedAt}");
	}

	var jsonRequest = JsonSerializer.SerializeToUtf8Bytes(new
	{
		submissionId = request.SubmissionId,
		assignmentId = request.AssignmentId,
		studentId = request.StudentId,
		answerText = request.AnswerText
	}, jsonOptions);
	var jsonReply = JsonSerializer.SerializeToUtf8Bytes(new
	{
		submissionId = reply.SubmissionId,
		score = reply.Score,
		feedback = reply.Feedback,
		grader = reply.Grader
	}, jsonOptions);
	var protobufRequestBytes = request.CalculateSize() + 5;
	var protobufReplyBytes = reply.CalculateSize() + 5;

	Console.WriteLine("Payload size comparison (message body; gRPC adds a 5-byte prefix, HTTP/2 headers excluded):");
	Console.WriteLine($"  Request : JSON {jsonRequest.Length} B | Protobuf {protobufRequestBytes} B");
	Console.WriteLine($"  Response: JSON {jsonReply.Length} B | Protobuf {protobufReplyBytes} B");
}
catch (RpcException exception)
{
	Console.WriteLine($"gRPC {exception.StatusCode}: {exception.Status.Detail}");
	Environment.ExitCode = 1;
}
