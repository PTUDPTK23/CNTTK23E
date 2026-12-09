using System.Collections.Concurrent;
using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    private readonly ConcurrentDictionary<string, List<GradeRecord>> _historyByStudent =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private int _nextSubmissionId = 1001;

    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        var normalizedAnswer = (request.AnswerText ?? string.Empty).Trim();
        var studentId = (request.StudentId ?? string.Empty).Trim();

        var score = normalizedAnswer.Length switch
        {
            >= 80 => 10,
            >= 40 => 8,
            >= 12 => 6,
            _ => 3
        };

        var feedback = score >= 8
            ? "Bai nop co cau tra loi ro rang, du thong tin chinh."
            : "Bai nop can bo sung lap luan va vi du cu the hon.";

        int assignedId;
        lock (_lock)
        {
            assignedId = request.SubmissionId > 0 && request.SubmissionId >= _nextSubmissionId
                ? request.SubmissionId
                : _nextSubmissionId;
            _nextSubmissionId = Math.Max(_nextSubmissionId + 1, assignedId + 1);
        }

        var gradedAt = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'");
        var record = new GradeRecord
        {
            SubmissionId = assignedId,
            AssignmentId = request.AssignmentId,
            StudentId = studentId,
            Score = score,
            Feedback = feedback,
            GradedAt = gradedAt
        };

        if (!string.IsNullOrWhiteSpace(studentId))
        {
            var list = _historyByStudent.GetOrAdd(studentId, _ => new List<GradeRecord>());
            lock (list)
            {
                list.Add(record);
            }
        }

        Console.WriteLine($"[Grading] cham bai {assignedId} cua {studentId}: {score} diem");

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = assignedId,
            Score = score,
            Feedback = feedback,
            Grader = "Grading.GrpcService"
        });
    }

    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request,
        ServerCallContext context)
    {
        var studentId = (request.StudentId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));
        }

        var reply = new HistoryReply
        {
            StudentId = studentId
        };

        if (_historyByStudent.TryGetValue(studentId, out var list))
        {
            lock (list)
            {
                reply.Records.AddRange(list);
            }
        }

        return Task.FromResult(reply);
    }
}
