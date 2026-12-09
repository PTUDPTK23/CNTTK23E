using System.Collections.Concurrent;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class GradingHistoryStore
{
    private readonly ConcurrentDictionary<string, ConcurrentQueue<GradeRecord>> _records = new(StringComparer.Ordinal);

    public void Add(GradeRecord record)
    {
        var records = _records.GetOrAdd(record.StudentId, _ => new ConcurrentQueue<GradeRecord>());
        records.Enqueue(record.Clone());
    }

    public IReadOnlyCollection<GradeRecord> GetForStudent(string studentId)
    {
        if (!_records.TryGetValue(studentId, out var records))
        {
            return Array.Empty<GradeRecord>();
        }

        return records.Select(record => record.Clone()).ToArray();
    }
}