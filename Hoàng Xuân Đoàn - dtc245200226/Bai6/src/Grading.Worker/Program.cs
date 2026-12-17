using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
var delaySeconds = int.TryParse(
    Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"),
    out var configuredDelay)
    ? configuredDelay
    : 2;

var factory = new ConnectionFactory { HostName = hostName };
await using var connection =
    await factory.CreateConnectionAsync($"Grading.Worker-{workerName}");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);
await channel.ExchangeDeclareAsync(
    MessagingNames.SubmissionGradedExchange,
    type: ExchangeType.Fanout,
    durable: true,
    autoDelete: false);
await channel.BasicQosAsync(
    prefetchSize: 0,
    prefetchCount: 1,
    global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(delivery.Body.Span);
        var job = JsonSerializer.Deserialize<GradingJobMessage>(json);
        if (job is null)
        {
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: false);
            return;
        }

        var score = Grade(job.AnswerText);
        Console.WriteLine(
            $"[{workerName}] Nhan #{job.SubmissionId} " +
            $"(priority={job.Priority}), cham {delaySeconds}s...");
        await Task.Delay(TimeSpan.FromSeconds(delaySeconds));

        var gradedEvent = new SubmissionGradedEvent(
            job.SubmissionId,
            job.AssignmentId,
            job.StudentId,
            score,
            workerName,
            DateTimeOffset.UtcNow);
        var eventBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gradedEvent));
        var eventProperties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = job.SubmissionId.ToString(),
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: MessagingNames.SubmissionGradedExchange,
            routingKey: string.Empty,
            mandatory: false,
            basicProperties: eventProperties,
            body: eventBody);
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);

        Console.WriteLine(
            $"[{workerName}] Da cham submission {job.SubmissionId}: " +
            $"score={score}, student={job.StudentId}, priority={job.Priority}");
    }
    catch (JsonException)
    {
        await channel.BasicNackAsync(
            delivery.DeliveryTag,
            multiple: false,
            requeue: false);
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine(
            $"[{workerName}] Loi tam thoi: {exception.Message}");
        await channel.BasicNackAsync(
            delivery.DeliveryTag,
            multiple: false,
            requeue: true);
    }
};

await channel.BasicConsumeAsync(
    MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine(
    $"[{workerName}] Dang lang nghe hang doi {MessagingNames.GradingQueue}.");
Console.WriteLine("Nhan Ctrl+C de dung worker.");

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cancellation.Token);
}
catch (OperationCanceledException)
{
}

static int Grade(string answerText)
{
    if (answerText.Length >= 80) return 10;
    if (answerText.Length >= 40) return 8;
    if (answerText.Length >= 12) return 6;
    return 3;
}
