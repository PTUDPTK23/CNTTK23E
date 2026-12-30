using System.Collections.Concurrent;
using OpsDemo.Shared;

// Tu kham suc khoe cho Docker HEALTHCHECK (khong phu thuoc curl)
if (args.Contains("--health"))
{
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var r = await probe.GetAsync("http://localhost:8080/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<TaskStore>();
builder.Services.AddHostedService<DemoWorkerService>();

var app = builder.Build();

app.MapGet("/health", () => Results.Text("Healthy", "text/plain"));

app.MapGet("/api/work", (TaskStore store, ILogger<Program> logger) =>
{
    var callNo = store.IncrementCalls();
    logger.LogInformation("{Tag} Nhan GET /api/work lan {CallNo} (PID={PID})",
        StudentInfo.Tag, callNo, Environment.ProcessId);

    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        backend = Environment.MachineName,
        processId = Environment.ProcessId,
        calls = callNo,
        tasksReceived = store.Count
    });
});

app.Logger.LogInformation("{Tag} BackendWorker khoi dong. PID={PID}, May={Machine}",
    StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);

app.Run();
return 0;

public sealed class TaskStore
{
    private int _calls;
    private readonly ConcurrentQueue<string> _pending = new();
    private readonly List<object> _tasks = [];
    private readonly object _lock = new();

    public int IncrementCalls() => Interlocked.Increment(ref _calls);
    public int Count { get { lock (_lock) return _tasks.Count; } }

    public int ProcessPending()
    {
        var count = 0;
        while (_pending.TryDequeue(out _)) count++;
        return count;
    }
}

public sealed class DemoWorkerService(
    TaskStore store,
    ILogger<DemoWorkerService> logger) : BackgroundService
{
    private int _taskCount;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("{Tag} Worker bat dau. PID={PID}, May={Machine}",
            StudentInfo.Tag, Environment.ProcessId, Environment.MachineName);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var processed = store.ProcessPending();
                _taskCount += processed;
                logger.LogInformation("{Tag} Xu ly {Count} task, tong {Total} luc {Time}",
                    StudentInfo.Tag, processed, _taskCount, DateTime.Now.ToString("HH:mm:ss"));
            }
        }
        catch (OperationCanceledException)
        {
            // Binh thuong khi dung dich vu
        }
    }
}
