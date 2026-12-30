// See https://aka.ms/new-console-template for more information
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};
await using var connection = await ConnectWithRetryAsync(factory);
await using var channel = await connection.CreateChannelAsync();
await using var publishChannel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true,
    exclusive: false, autoDelete: false, arguments: null);
await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange,
    ExchangeType.Topic, durable: true, autoDelete: false);

var consumer = new AsyncEventingBasicConsumer(channel);
var processingGate = new SemaphoreSlim(1, 1);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    await processingGate.WaitAsync();
    try
    {
    GradingJobMessage? job;
    try
    {
        job = JsonSerializer.Deserialize<GradingJobMessage>(Encoding.UTF8.GetString(eventArgs.Body.Span));
    }
    catch (JsonException)
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }
    if (job is null)
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }
    var score = Grade(job.AnswerText);
    await Task.Delay(TimeSpan.FromSeconds(2));
    var gradedEvent = new SubmissionGradedEvent(job.SubmissionId, job.AssignmentId,
        job.StudentId, score, "Graded", DateTimeOffset.UtcNow);
    await PublishGradedEventAsync(publishChannel, gradedEvent);
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da cham submission {job.SubmissionId}: score={score}. Da phat event submission.graded.");
    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
    }
    finally
    {
        processingGate.Release();
    }
};
await channel.BasicConsumeAsync(MessagingNames.GradingQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang nghe job va se phat event submission.graded.");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung worker.");
await Task.Delay(Timeout.InfiniteTimeSpan);

static async Task<IConnection> ConnectWithRetryAsync(ConnectionFactory factory)
{
    Exception? last = null;
    for (var attempt = 1; attempt <= 5; attempt++)
    {
        try { return await factory.CreateConnectionAsync(); }
        catch (Exception ex) when (attempt < 5)
        {
            last = ex;
            var delay = TimeSpan.FromMilliseconds((1 << (attempt - 1)) * 1000
                * (0.8 + Random.Shared.NextDouble() * 0.4));
            Console.WriteLine($"{StudentInfo.Tag} RabbitMQ chua san sang, thu lai lan {attempt} sau {delay.TotalMilliseconds:F0}ms: {ex.GetType().Name}");
            await Task.Delay(delay);
        }
    }
    throw last ?? new InvalidOperationException("RabbitMQ connection failed");
}

static async Task PublishGradedEventAsync(IChannel channel, SubmissionGradedEvent gradedEvent)
{
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gradedEvent));
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = gradedEvent.SubmissionId.ToString(CultureInfo.InvariantCulture),
        Type = nameof(SubmissionGradedEvent),
        Persistent = true
    };
    await channel.BasicPublishAsync(MessagingNames.SubmissionEventsExchange,
        MessagingNames.SubmissionGradedRoutingKey, mandatory: false,
        basicProperties: properties, body: body);
}

static int Grade(string answerText)
{
    var normalized = answerText.Trim();
    return normalized.Length switch
    {
        >= 80 => 10,
        >= 40 => 8,
        >= 12 => 6,
        _ => 3
    };
}
