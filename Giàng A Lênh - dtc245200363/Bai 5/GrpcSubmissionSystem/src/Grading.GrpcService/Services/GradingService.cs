using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    private static readonly ConcurrentDictionary<int, GradeRecord> Records = new();
    private static readonly ConcurrentDictionary<Guid, Watcher> Watchers = new();
    private sealed record Watcher(string StudentId, Channel<GradeRecord> Channel);

    public override async Task<GradeSubmissionReply> GradeSubmission(GradeSubmissionRequest request, ServerCallContext context)
    {
        var answer = request.AnswerText ?? string.Empty;
        var normalized = answer.Trim();
        var score = normalized.Length switch { >= 80 => 10, >= 40 => 8, >= 12 => 6, _ => 3 };
        var feedback = score >= 8 ? "Bai nop co cau tra loi ro rang, du thong tin chinh." : "Bai nop can bo sung lap luan va vi du cu the hon.";
        var record = new GradeRecord
        {
            SubmissionId = request.SubmissionId, AssignmentId = request.AssignmentId,
            StudentId = request.StudentId.Trim(), Score = score, Feedback = feedback,
            GradedAt = DateTimeOffset.UtcNow.ToString("O")
        };
        Records[record.SubmissionId] = record;
        foreach (var watcher in Watchers.Values.Where(w => w.StudentId == record.StudentId))
            watcher.Channel.Writer.TryWrite(record);
        Console.WriteLine($"[Grading] cham bai {record.SubmissionId} cua {record.StudentId}: {score} diem");
        return new GradeSubmissionReply { SubmissionId = record.SubmissionId, Score = score, Feedback = feedback, Grader = "Grading.GrpcService" };
    }

    public override Task<HistoryReply> GetSubmissionHistory(HistoryRequest request, ServerCallContext context)
    {
        var student = request.StudentId.Trim();
        if (string.IsNullOrWhiteSpace(student)) throw new RpcException(new Status(StatusCode.InvalidArgument, "student_id khong duoc rong."));
        var reply = new HistoryReply { StudentId = student };
        reply.Records.Add(Records.Values.Where(r => r.StudentId == student).OrderByDescending(r => r.GradedAt));
        return Task.FromResult(reply);
    }

    public override async Task WatchSubmissions(WatchRequest request, IServerStreamWriter<GradeRecord> responseStream, ServerCallContext context)
    {
        var student = request.StudentId.Trim();
        if (string.IsNullOrWhiteSpace(student)) throw new RpcException(new Status(StatusCode.InvalidArgument, "student_id khong duoc rong."));
        var id = Guid.NewGuid();
        var channel = Channel.CreateUnbounded<GradeRecord>();
        Watchers[id] = new Watcher(student, channel);
        try
        {
            await foreach (var record in channel.Reader.ReadAllAsync(context.CancellationToken))
                await responseStream.WriteAsync(record);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested) { }
        finally { Watchers.TryRemove(id, out _); channel.Writer.TryComplete(); }
    }
}
