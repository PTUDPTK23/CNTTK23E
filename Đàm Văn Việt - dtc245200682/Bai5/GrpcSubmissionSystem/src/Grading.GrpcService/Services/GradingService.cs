using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService(IConfiguration configuration)
    : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override async Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request, ServerCallContext context)
    {
        var reply = GradingLogic.Grade(request);
        var delay = configuration.GetValue<int>("GradingDelayMs");
        if (delay > 0)
            await Task.Delay(delay, context.CancellationToken);
        context.CancellationToken.ThrowIfCancellationRequested();
        if (request.StudentId != "BENCH")
            Console.WriteLine($"[Grading] cham bai {request.SubmissionId} cua {request.StudentId}: {reply.Score} diem");
        return reply;
    }
}
