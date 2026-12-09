using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(
        provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

app.MapGet("/", () =>
    "Submission.GrpcApi dang chay. POST /api/submissions -> gRPC " + gradingUrl);

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient) =>
{
    var answerText = request.AnswerText ?? string.Empty;
    var submissionId = Interlocked.Increment(ref SubmissionState.NextSubmissionId);

    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(
            new GradeSubmissionRequest
            {
                SubmissionId = submissionId,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId ?? string.Empty,
                AnswerText = answerText
            },
            deadline: DateTime.UtcNow.AddSeconds(3));

        return Results.Ok(new SubmissionResult(
            submissionId,
            reply.Score,
            reply.Feedback,
            reply.Grader));
    }
    catch (RpcException ex)
    {
        return Results.Json(
            new ProblemResponse(
                "Dich vu cham bai khong phan hoi",
                $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
                503),
            statusCode: 503);
    }
});

app.MapGet("/api/submissions/history/{studentId}", async (
    string studentId,
    GradingService.GradingServiceClient gradingClient) =>
{
    try
    {
        var reply = await gradingClient.GetSubmissionHistoryAsync(
            new HistoryRequest { StudentId = studentId },
            deadline: DateTime.UtcNow.AddSeconds(3));

        return Results.Ok(new
        {
            studentId = reply.StudentId,
            records = reply.Records.Select(record => new
            {
                submissionId = record.SubmissionId,
                assignmentId = record.AssignmentId,
                studentId = record.StudentId,
                score = record.Score,
                feedback = record.Feedback,
                gradedAt = record.GradedAt
            })
        });
    }
    catch (RpcException ex)
    {
        var statusCode = ex.StatusCode == StatusCode.InvalidArgument ? 400 : 503;
        return Results.Json(
            new ProblemResponse(
                "Khong the lay lich su bai nop",
                $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
                statusCode),
            statusCode: statusCode);
    }
});

app.Run();

public record SubmitAssignmentRequest(
    int AssignmentId,
    string? StudentId,
    string? AnswerText);

public record SubmissionResult(
    int SubmissionId,
    int Score,
    string Feedback,
    string Grader);

public record ProblemResponse(
    string Title,
    string Detail,
    int Status);

internal static class SubmissionState
{
    internal static int NextSubmissionId = 1000;
}
