using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var mode = args.FirstOrDefault()?.ToLowerInvariant();

if (mode == "producer")
{
    var taskCount = args.Length > 1 && int.TryParse(args[1], out var count) && count > 0
        ? count
        : 5;

    await Producer.PublishAsync(taskCount);
    return;
}

if (mode is not null and not "worker")
{
    Console.WriteLine("Cach dung: dotnet run -- worker | producer [so-luong]");
    return;
}

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<TaskQueueWorker>();
await builder.Build().RunAsync();
