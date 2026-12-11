using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(p => new GradingService.GradingServiceClient(p.GetRequiredService<GrpcChannel>()));
var app = builder.Build();
app.MapGet("/", () => $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

app.MapPost("/api/submissions", async (SubmitAssignmentRequest request, GradingService.GradingServiceClient gradingClient, CancellationToken cancellationToken) =>
{
    var invalid = Validate(request);
    if (invalid is not null) return Results.BadRequest(new { error = invalid });
    var submissionId = SubmissionIds.Next();
    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(new GradeSubmissionRequest
        {
            SubmissionId = submissionId, AssignmentId = request.AssignmentId,
            StudentId = request.StudentId!.Trim(), AnswerText = request.AnswerText ?? string.Empty
        }, deadline: DateTime.UtcNow.AddSeconds(3), cancellationToken: cancellationToken);
        return Results.Ok(new SubmissionResult(reply.SubmissionId, request.AssignmentId, request.StudentId!.Trim(), reply.Score, reply.Feedback, reply.Grader));
    }
    catch (RpcException ex)
    {
        return Results.Problem(title: "Dich vu cham bai khong phan hoi", detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/submissions/history/{studentId}", async (string studentId, GradingService.GradingServiceClient client, CancellationToken cancellationToken) =>
{
    try
    {
        var result = await client.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = studentId }, deadline: DateTime.UtcNow.AddSeconds(3), cancellationToken: cancellationToken);
        return Results.Ok(new { result.StudentId, records = result.Records.Select(r => new SubmissionResult(r.SubmissionId, r.AssignmentId, r.StudentId, r.Score, r.Feedback, "Grading.GrpcService", r.GradedAt)) });
    }
    catch (RpcException ex) { return Results.Problem(title: "Khong lay duoc lich su", detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}", statusCode: 503); }
});

// Bài mở rộng BT3: đường REST dùng cùng quy tắc chấm để so sánh với lời gọi gRPC.
app.MapPost("/api/grading", (SubmitAssignmentRequest request) =>
{
    var invalid = Validate(request);
    if (invalid is not null) return Results.BadRequest(new { error = invalid });
    var id = SubmissionIds.Next();
    return Results.Ok(Grade(id, request));
});
app.Run();

static string? Validate(SubmitAssignmentRequest request)
{
    if (request.AssignmentId <= 0) return "assignmentId phai lon hon 0.";
    if (string.IsNullOrWhiteSpace(request.StudentId)) return "studentId khong duoc rong.";
    if (request.AnswerText is null) return "answerText la bat buoc va khong duoc null.";
    return null;
}
static SubmissionResult Grade(int id, SubmitAssignmentRequest request)
{
    var length = request.AnswerText!.Trim().Length;
    var score = length switch { >= 80 => 10, >= 40 => 8, >= 12 => 6, _ => 3 };
    var feedback = score >= 8 ? "Bai nop co cau tra loi ro rang, du thong tin chinh." : "Bai nop can bo sung lap luan va vi du cu the hon.";
    return new SubmissionResult(id, request.AssignmentId, request.StudentId!.Trim(), score, feedback, "Submission.GrpcApi REST");
}
static class SubmissionIds { private static int _next = 1000; public static int Next() => Interlocked.Increment(ref _next); }
record SubmitAssignmentRequest(int AssignmentId, string? StudentId, string? AnswerText);
record SubmissionResult(int SubmissionId, int AssignmentId, string StudentId, int Score, string Feedback, string Grader, string? GradedAt = null);
