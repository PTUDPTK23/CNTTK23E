namespace BackendWorker;

internal sealed class FaultController
{
    private readonly object _sync = new();
    private readonly Dictionary<string, FaultSetting> _settings = new(StringComparer.OrdinalIgnoreCase);

    public void Configure(string mode, int count, int delayMs)
    {
        lock (_sync)
        {
            _settings[mode] = new FaultSetting(count, delayMs);
        }
    }

    public bool TryConsume(string mode, out int delayMs)
    {
        lock (_sync)
        {
            if (!_settings.TryGetValue(mode, out var setting) || setting.Count <= 0)
            {
                delayMs = 0;
                return false;
            }

            delayMs = setting.DelayMs;
            _settings[mode] = setting with { Count = setting.Count - 1 };
            return true;
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            _settings.Clear();
        }
    }

    private sealed record FaultSetting(int Count, int DelayMs);
}
