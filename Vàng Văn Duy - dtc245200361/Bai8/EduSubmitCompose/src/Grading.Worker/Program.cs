using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var factory = new ConnectionFactory
{
    HostName = hostName,
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};

IConnection? connection = null;
var retryDelaysSeconds = new[] { 1, 2, 4, 8 };
for (var attempt = 0; connection is null; attempt++)
{
    try
    {
        connection = await factory.CreateConnectionAsync();
    }
    catch (Exception exception)
    {
        if (attempt >= retryDelaysSeconds.Length)
        {
            Console.Error.WriteLine(
                $"{StudentInfo.Tag} Het so lan ket noi RabbitMQ toi host '{hostName}': {exception.GetType().Name} - {exception.Message}");
            return 1;
        }

        var delay = TimeSpan.FromSeconds(retryDelaysSeconds[attempt])
            + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 251));
        Console.Error.WriteLine(
            $"{StudentInfo.Tag} Ket noi RabbitMQ lan {attempt + 1} that bai ({exception.GetType().Name}); thu lai sau {delay.TotalSeconds:F2} giay.");
        await Task.Delay(delay);
    }
}

await using var ownedConnection = connection;
await using var channel = await ownedConnection.CreateChannelAsync();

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

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    GradingJobMessage? job;
    try
    {
        var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
        job = JsonSerializer.Deserialize<GradingJobMessage>(json);
    }
    catch (JsonException exception)
    {
        Console.Error.WriteLine($"{StudentInfo.Tag} Job JSON khong hop le: {exception.Message}");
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

    var gradedEvent = new SubmissionGradedEvent(
        job.SubmissionId,
        job.AssignmentId,
        job.StudentId,
        score,
        "Graded",
        DateTimeOffset.UtcNow);

    try
    {
        await PublishGradedEventAsync(channel, gradedEvent);
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"{StudentInfo.Tag} Khong phat duoc ket qua: {exception.Message}");
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: true);
        return;
    }

    Console.WriteLine(
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da cham submission {job.SubmissionId}: score={score}. Da phat event submission.graded.");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang nghe job va se phat event submission.graded.");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung worker.");
await Task.Delay(Timeout.InfiniteTimeSpan);
return 0;

static async Task PublishGradedEventAsync(
    IChannel channel,
    SubmissionGradedEvent gradedEvent)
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
        routingKey: MessagingNames.SubmissionGradedRoutingKey,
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
