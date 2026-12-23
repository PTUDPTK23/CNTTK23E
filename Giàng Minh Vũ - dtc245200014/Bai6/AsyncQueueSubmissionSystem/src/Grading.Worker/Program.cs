using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var pt1DemoMode = string.Equals(configuration["PT1_DEMO_MODE"], "true", StringComparison.OrdinalIgnoreCase);
var isProduction = new[]
{
    Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"),
    Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
    configuration["DOTNET_ENVIRONMENT"],
    configuration["ASPNETCORE_ENVIRONMENT"]
}.Any(value => string.Equals(value, "Production", StringComparison.OrdinalIgnoreCase));
if (pt1DemoMode && isProduction)
    throw new InvalidOperationException("PT1_DEMO_MODE cannot be enabled in Production.");
var pt1HoldSeconds = int.TryParse(configuration["PT1_HOLD_SECONDS"], out var holdSeconds)
    ? Math.Clamp(holdSeconds, 1, 300)
    : 120;

var hostName = configuration["RabbitMq:HostName"] ?? "localhost";
var port = int.TryParse(configuration["RabbitMq:Port"], out var configuredPort) ? configuredPort : 5673;
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? configuration["Worker:Name"] ?? "W1";
var gradingDelay = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS") ?? configuration["Worker:GradingDelaySeconds"], out var seconds)
    ? Math.Clamp(seconds, 0, 3600)
    : 2;

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    shutdown.Cancel();
};

var factory = new ConnectionFactory
{
    HostName = hostName,
    Port = port,
    AutomaticRecoveryEnabled = true
};

Console.WriteLine($"[{workerName}] Connecting to RabbitMQ at {hostName}:{port}; default grading delay={gradingDelay}s.");
if (pt1DemoMode)
    Console.WriteLine($"[{workerName}] PT1 demo enabled; at most one marked message will remain unacked for {pt1HoldSeconds}s. Press Ctrl+C to release it sooner.");
await using var connection = await factory.CreateConnectionAsync(shutdown.Token);
await using var channel = await connection.CreateChannelAsync(cancellationToken: shutdown.Token);
await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true, exclusive: false,
    autoDelete: false, arguments: null, cancellationToken: shutdown.Token);
await channel.BasicQosAsync(0, 1, global: false, cancellationToken: shutdown.Token);
var pt1Held = 0;

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    GradingJobMessage? job;
    try
    {
        job = JsonSerializer.Deserialize<GradingJobMessage>(delivery.Body.Span);
        if (job is null || string.IsNullOrWhiteSpace(job.StudentId) ||
            (string.IsNullOrWhiteSpace(job.AnswerText) && !job.IsPt1Demo))
            throw new JsonException("The grading job is empty or missing required fields.");
    }

    catch (Exception ex) when (ex is JsonException or NotSupportedException)
    {
        Console.Error.WriteLine($"[{workerName}] Invalid message; rejecting without requeue: {ex.Message}");
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken: shutdown.Token);
        return;
    }

    if (job!.IsPt1Demo)
    {
        if (!string.IsNullOrWhiteSpace(job.AnswerText))
        {
            Console.Error.WriteLine($"[{workerName}] PT1-marked message {job.SubmissionId} unexpectedly contains answerText; rejecting without requeue.");
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken: shutdown.Token);
            return;
        }
        if (!pt1DemoMode)
        {
            Console.WriteLine($"[{workerName}] Discarding identified PT1 demo message {job.SubmissionId}; PT1 mode is off.");
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken: shutdown.Token);
            return;
        }
        if (Interlocked.CompareExchange(ref pt1Held, 1, 0) != 0)
        {
            Console.Error.WriteLine($"[{workerName}] A PT1 message is already held; rejecting extra PT1 message {job.SubmissionId} without requeue.");
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken: shutdown.Token);
            return;
        }
        Console.Error.WriteLine($"[{workerName}] PT1 TEST FAILURE: submission={job.SubmissionId} is missing answerText. Holding delivery unacked; no ACK/NACK or retry. It will be released on Ctrl+C or the {pt1HoldSeconds}s safety timeout.");
        _ = Task.Delay(TimeSpan.FromSeconds(pt1HoldSeconds), shutdown.Token).ContinueWith(
            delay => { if (!delay.IsCanceled) shutdown.Cancel(); }, TaskScheduler.Default);
        return;
    }

    if (delivery.Redelivered)
    {
        Console.WriteLine($"[{workerName}] GIAO LAI submission={job.SubmissionId}, student={job.StudentId}, priority={job.Priority}.");
    }
    else
    {
        Console.WriteLine($"[{workerName}] Received submission={job.SubmissionId}, student={job.StudentId}, priority={job.Priority}.");
    }
    try
    {
        var delay = job.Priority == 3 ? TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(gradingDelay);
        await Task.Delay(delay, shutdown.Token);
        var score = Grade(job.AnswerText);
        Console.WriteLine($"[{workerName}] Da cham submission={job.SubmissionId}, score={score}, priority={job.Priority}.");
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken: shutdown.Token);
    }
    catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
    {
        Console.WriteLine($"[{workerName}] Stopping during grading; delivery remains unacked and will be requeued when connection closes.");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[{workerName}] Grading failed for submission={job.SubmissionId}: {ex.Message}; requeueing.");
        try { await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, cancellationToken: CancellationToken.None); }
        catch (Exception nackError) { Console.Error.WriteLine($"[{workerName}] NACK failed; broker will recover the unacked delivery: {nackError.Message}"); }
    }
};

var consumerTag = await channel.BasicConsumeAsync(MessagingNames.GradingQueue, autoAck: false, consumer,
    cancellationToken: shutdown.Token);
Console.WriteLine($"[{workerName}] Consuming {MessagingNames.GradingQueue}. Press Ctrl+C to stop.");
try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, shutdown.Token);
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }

try { await channel.BasicCancelAsync(consumerTag, cancellationToken: CancellationToken.None); }
catch (Exception ex) { Console.Error.WriteLine($"[{workerName}] Consumer cancellation notice: {ex.Message}"); }

static int Grade(string answerText) => answerText.Length switch
{
    >= 80 => 10,
    >= 40 => 8,
    >= 12 => 6,
    _ => 3
};
