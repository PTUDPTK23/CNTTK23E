public sealed class TaskStore
{
    private readonly object _gate = new();
    private readonly List<StoredTask> _tasks = [];
    private readonly Dictionary<string, BackendTaskResult> _idempotency = new(StringComparer.Ordinal);
    private int _nextTaskNo;

    public int Count { get { lock (_gate) return _tasks.Count; } }
    public int Processed { get { lock (_gate) return _tasks.Count(task => task.Processed); } }

    public BackendTaskResult Add(BackendTask task, string key)
    {
        lock (_gate)
        {
            if (!string.IsNullOrWhiteSpace(key) && _idempotency.TryGetValue(key, out var previous))
                return previous with { Replay = true };

            var result = new BackendTaskResult(++_nextTaskNo, task.JobId, task.Title, Environment.MachineName, Replay: false);
            _tasks.Add(new StoredTask(result));
            if (!string.IsNullOrWhiteSpace(key)) _idempotency.Add(key, result);
            return result;
        }
    }

    public IReadOnlyList<object> Snapshot()
    {
        lock (_gate)
            return _tasks.Select(task => (object)new
            {
                task.Result.TaskNo, task.Result.JobId, task.Result.Title, task.Result.Backend, task.Processed
            }).ToArray();
    }

    public int ProcessPending()
    {
        lock (_gate)
        {
            var pending = _tasks.Where(task => !task.Processed).ToArray();
            foreach (var task in pending) task.Processed = true;
            return pending.Length;
        }
    }

    private sealed class StoredTask(BackendTaskResult result)
    {
        public BackendTaskResult Result { get; } = result;
        public bool Processed { get; set; }
    }
}

public sealed class FaultSwitch
{
    private readonly Lock _lock = new();
    private string _mode = "none";
    private int _left;
    private int _delayMs;

    public void Set(string mode, int count, int delayMs)
    {
        lock (_lock) { _mode = mode; _left = count; _delayMs = delayMs; }
    }

    public (string Mode, int DelayMs) Take()
    {
        lock (_lock)
        {
            if (_left <= 0 || _mode == "none") return ("none", 0);
            _left--;
            return (_mode, _delayMs);
        }
    }
}
