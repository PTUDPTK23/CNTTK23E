using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Http.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<JsonOptions>(options => options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);

var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";
builder.Services.AddSingleton(GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(sp => new GradingService.GradingServiceClient(sp.GetRequiredService<GrpcChannel>()));

var app = builder.Build();
app.Urls.Add("http://localhost:5000");

var nextSubmissionId = 1000;
app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest? body,
    GradingService.GradingServiceClient gradingClient,
    HttpContext httpContext) =>
{
    if (body is null || body.AssignmentId <= 0 || string.IsNullOrWhiteSpace(body.StudentId) || string.IsNullOrWhiteSpace(body.AnswerText))
    {
        return Results.BadRequest(new { error = "assignmentId, studentId, and non-empty answerText are required." });
    }

    var submissionId = Interlocked.Increment(ref nextSubmissionId);
    var request = new GradeSubmissionRequest
    {
        SubmissionId = submissionId,
        AssignmentId = body.AssignmentId,
        StudentId = body.StudentId.Trim(),
        AnswerText = body.AnswerText
    };

    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(
            request,
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: httpContext.RequestAborted);

        return Results.Ok(new SubmitAssignmentResponse(
            reply.SubmissionId, reply.Score, reply.Feedback, reply.Grader));
    }
    catch (RpcException ex) when (ex.StatusCode != StatusCode.Cancelled || !httpContext.RequestAborted.IsCancellationRequested)
    {
        app.Logger.LogWarning(ex, "Grading service call failed with {StatusCode}.", ex.StatusCode);
        return Results.Json(new { error = "Grading service is unavailable." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();

internal sealed record SubmitAssignmentRequest(int AssignmentId, string? StudentId, string? AnswerText);
internal sealed record SubmitAssignmentResponse(int SubmissionId, int Score, string Feedback, string Grader);
