using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService(ILogger<GradingService> logger) : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        if (request.SubmissionId <= 0)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "submission_id must be positive."));
        }

        if (request.AssignmentId <= 0 || string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "assignment_id and student_id are required."));
        }

        var answer = request.AnswerText?.Trim() ?? string.Empty;
        if (answer.Length == 0)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "answer_text is required."));
        }

        var score = answer.Length switch
        {
            >= 80 => 10,
            >= 40 => 8,
            >= 12 => 6,
            _ => 3
        };
        var feedback = $"Bài nộp có {answer.Length} ký tự sau khi chuẩn hóa; đạt {score}/10 điểm.";

        logger.LogInformation(
            "Graded submission {SubmissionId} for assignment {AssignmentId}, student {StudentId}: {Score}/10",
            request.SubmissionId, request.AssignmentId, request.StudentId, score);

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = "Grading.GrpcService"
        });
    }
}
