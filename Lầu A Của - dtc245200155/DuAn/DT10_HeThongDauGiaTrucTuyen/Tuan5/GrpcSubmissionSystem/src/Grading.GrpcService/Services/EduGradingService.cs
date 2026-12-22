using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public class EduGradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        Console.WriteLine($"[Grading] cham bai {request.SubmissionId}");

        var trimmedLength = (request.AnswerText ?? string.Empty).Trim().Length;
        var (score, feedback) = trimmedLength switch
        {
            >= 80 => (10, "Xuat sac: cau tra loi day du va chi tiet."),
            >= 40 => (8, "Tot: cau tra loi ro rang, dat yeu cau."),
            >= 12 => (6, "Dat: cau tra loi ngan, can bo sung them."),
            _     => (3, "Chua dat: cau tra loi qua ngan.")
        };

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = "Grading.GrpcService"
        });
    }
}
