// ===== Bai 8 - PI 8.3 + BT3: Grading.Worker - retry ket noi RabbitMQ (1, 2, 4, 8s + jitter) =====
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var routingKey = Environment.GetEnvironmentVariable("GRADING_ROUTING_KEY") ?? MessagingNames.SubmissionGradedRoutingKey;

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};

// BT3: thu lai ket noi RabbitMQ lan dau theo backoff cap so nhan (1s, 2s, 4s, 8s) + jitter
IConnection? connection = null;
int[] baseDelaysSec = [1, 2, 4, 8];
for (var attempt = 0; attempt <= baseDelaysSec.Length; attempt++)
{
    try
    {
        connection = await factory.CreateConnectionAsync();
        break;
    }
    catch (Exception ex) when (attempt < baseDelaysSec.Length)
    {
        var jitterMs = Random.Shared.Next(100, 450);
        var waitMs = baseDelaysSec[attempt] * 1000 + jitterMs;
        Console.WriteLine($"{StudentInfo.Tag} [BT3 Retry {attempt + 1}/{baseDelaysSec.Length}] Chua ket noi duoc RabbitMQ ({rabbitMqHostName}): {ex.GetType().Name}. Cho {waitMs} ms...");
        await Task.Delay(waitMs);
    }
}

await using var conn = connection!;
await using var channel = await conn.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    var job = JsonSerializer.Deserialize<GradingJobMessage>(json);

    if (job is null)
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var score = Grade(job.AnswerText);
    await Task.Delay(TimeSpan.FromSeconds(2));

    var gradedEvent = new SubmissionGradedEvent(
        job.SubmissionId,
        job.AssignmentId,
        job.StudentId,
        score,
        "Graded",
        DateTimeOffset.UtcNow);

    await PublishGradedEventAsync(channel, gradedEvent, routingKey);

    Console.WriteLine(
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da cham submission {job.SubmissionId}: score={score}. Da phat event {routingKey}.");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang nghe job va se phat event {routingKey} (May={Environment.MachineName}).");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung worker.");
await Task.Delay(Timeout.InfiniteTimeSpan);

static async Task PublishGradedEventAsync(IChannel channel, SubmissionGradedEvent gradedEvent, string eventRoutingKey)
{
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gradedEvent));
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = gradedEvent.SubmissionId.ToString(CultureInfo.InvariantCulture),
        Type = nameof(SubmissionGradedEvent),
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: MessagingNames.SubmissionEventsExchange,
        routingKey: eventRoutingKey,
        mandatory: false,
        basicProperties: properties,
        body: body);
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
