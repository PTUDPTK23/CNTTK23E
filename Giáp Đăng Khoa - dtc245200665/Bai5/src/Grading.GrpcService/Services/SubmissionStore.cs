using System.Collections.Concurrent;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<string, List<GradeRecord>> _history = new();

    public void Add(GradeRecord record)
    {
        var records = _history.GetOrAdd(record.StudentId, _ => new List<GradeRecord>());
        lock (records)
        {
            records.Add(record);
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        if (!_history.TryGetValue(studentId, out var records))
        {
            return Array.Empty<GradeRecord>();
        }

        lock (records)
        {
            return records.Select(Clone).ToArray();
        }
    }

    private static GradeRecord Clone(GradeRecord record)
    {
        return new GradeRecord
        {
            SubmissionId = record.SubmissionId,
            AssignmentId = record.AssignmentId,
            StudentId = record.StudentId,
            Score = record.Score,
            Feedback = record.Feedback,
            GradedAt = record.GradedAt
        };
    }
}
