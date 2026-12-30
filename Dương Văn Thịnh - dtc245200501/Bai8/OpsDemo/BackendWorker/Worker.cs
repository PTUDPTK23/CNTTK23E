namespace BackendWorker;

internal sealed class Worker : BackgroundService
{
    private readonly JobQueue _queue;
    private readonly ILogger<Worker> _logger;

    public Worker(JobQueue queue, ILogger<Worker> logger)
    {
        _queue = queue;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _queue.ReadAllAsync(CancellationToken.None))
        {
            _logger.LogInformation(
                "Processing task {TaskNo} ({JobId}) for title {Title}",
                job.TaskNo,
                job.JobId,
                job.Title);

            _queue.MarkProcessing(job.TaskNo);
            await Task.Delay(TimeSpan.FromSeconds(job.WorkSeconds));
            _queue.MarkCompleted(job.TaskNo);
            _logger.LogInformation("Completed task {TaskNo} ({JobId})", job.TaskNo, job.JobId);
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Stopping gracefully; completing the job queue.");
        _queue.Complete();
        return base.StopAsync(cancellationToken);
    }
}
