public sealed class DemoWorkerService(TaskStore store, ILogger<DemoWorkerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var completed = store.ProcessPending();
                if (completed > 0)
                    logger.LogInformation("Da xu ly {Done} task; tong so task={TaskCount}", completed, store.Count);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        var completed = store.ProcessPending();
        logger.LogInformation("Da xu ly not {Done} task truoc khi dung", completed);
        await base.StopAsync(cancellationToken);
        logger.LogInformation("{Tag} Tam biet! BackendWorker da dung em", OpsDemo.Shared.StudentInfo.Tag);
    }
}
