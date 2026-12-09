using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
	new EduSubmit.Grpc.GradingService.GradingServiceClient(
		provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

var nextSubmissionId = 1000;

app.MapGet("/", () => $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");
app.MapPost("/api/submissions", async (
	SubmitAssignmentRequest request,
	EduSubmit.Grpc.GradingService.GradingServiceClient gradingClient,
	HttpContext httpContext) =>
{
	if (request.AssignmentId <= 0 ||
		string.IsNullOrWhiteSpace(request.StudentId) ||
		request.AnswerText is null)
	{
		return Results.BadRequest(new { error = "Can co assignmentId, studentId va answerText." });
	}

	var submissionId = Interlocked.Increment(ref nextSubmissionId);
	try
	{
		var reply = await gradingClient.GradeSubmissionAsync(
			new GradeSubmissionRequest
			{
				SubmissionId = submissionId,
				AssignmentId = request.AssignmentId,
				StudentId = request.StudentId.Trim(),
				AnswerText = request.AnswerText
			},
			deadline: DateTime.UtcNow.AddSeconds(3),
			cancellationToken: httpContext.RequestAborted);

		return Results.Ok(new SubmissionResult(
			reply.SubmissionId,
			reply.Score,
			reply.Feedback,
			reply.Grader));
	}
	catch (RpcException exception)
	{
		return Results.Problem(
			title: "Dich vu cham bai khong phan hoi",
			detail: $"gRPC {exception.StatusCode}: {exception.Status.Detail}",
			statusCode: StatusCodes.Status503ServiceUnavailable);
	}
});

app.Run();

internal sealed record SubmitAssignmentRequest(int AssignmentId, string? StudentId, string? AnswerText);

internal sealed record SubmissionResult(int SubmissionId, int Score, string Feedback, string Grader);
