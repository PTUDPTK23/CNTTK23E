using System.Collections.Concurrent;
using System.Threading.Channels;
using OpsDemo;

namespace BackendWorker;

internal sealed class JobQueue
{
    private readonly object _sync = new();
    private readonly Channel<BackendTask> _channel = Channel.CreateUnbounded<BackendTask>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private readonly ConcurrentDictionary<int, BackendTask> _tasks = new();
    private readonly Dictionary<string, int> _idempotencyKeys = new(StringComparer.Ordinal);
    private int _nextTaskNo = StudentInfo.JobIdBase;

    public (BackendTask Job, bool Duplicate) Enqueue(string title, string? idempotencyKey, int workSeconds)
    {
        lock (_sync)
        {
            if (!string.IsNullOrWhiteSpace(idempotencyKey) &&
                _idempotencyKeys.TryGetValue(idempotencyKey, out var existingTaskNo))
            {
                return (_tasks[existingTaskNo], true);
            }

            var taskNo = Interlocked.Increment(ref _nextTaskNo);
            var job = new BackendTask(
                taskNo,
                taskNo.ToString(System.Globalization.CultureInfo.InvariantCulture),
                title,
                "BackendWorker",
                "Queued",
                DateTimeOffset.UtcNow,
                workSeconds);

            _tasks[taskNo] = job;
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                _idempotencyKeys.Add(idempotencyKey, taskNo);
            }

            if (!_channel.Writer.TryWrite(job))
            {
                _tasks.TryRemove(taskNo, out _);
                if (!string.IsNullOrWhiteSpace(idempotencyKey))
                {
                    _idempotencyKeys.Remove(idempotencyKey);
                }

                throw new InvalidOperationException("The BackendWorker queue is no longer accepting jobs.");
            }

            return (job, false);
        }
    }

    public IAsyncEnumerable<BackendTask> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);

    public IReadOnlyList<BackendTask> GetAll() =>
        _tasks.Values.OrderBy(job => job.TaskNo).ToArray();

    public void MarkProcessing(int taskNo) =>
        UpdateStatus(taskNo, "Processing");

    public void MarkCompleted(int taskNo) =>
        UpdateStatus(taskNo, "Completed");

    public void Complete() => _channel.Writer.TryComplete();

    private void UpdateStatus(int taskNo, string status)
    {
        _tasks.AddOrUpdate(
            taskNo,
            _ => throw new KeyNotFoundException($"Job {taskNo} was not found."),
            (_, job) => job with { Reply = status });
    }
}

internal sealed record BackendTask(
    int TaskNo,
    string JobId,
    string Title,
    string Backend,
    string Reply,
    DateTimeOffset CreatedAt,
    int WorkSeconds);
