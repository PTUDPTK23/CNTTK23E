using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var worker = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
var delay = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var seconds) ? seconds : 2;
var duplicateMode = args.Contains("dup", StringComparer.OrdinalIgnoreCase);
var routingKey = Environment.GetEnvironmentVariable("GRADED_ROUTING_KEY") ?? MessagingNames.SubmissionGradedRoutingKey;
var rabbitHost = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = rabbitHost, ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}-{worker}" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(MessagingNames.GradingQueue, true, false, false, null);
await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange, ExchangeType.Topic, true, false, null);
await channel.BasicQosAsync(0, 1, false);
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    GradingJobMessage? job;
    try { job = JsonSerializer.Deserialize<GradingJobMessage>(ea.Body.Span, new JsonSerializerOptions(JsonSerializerDefaults.Web)); }
    catch (JsonException) { await channel.BasicNackAsync(ea.DeliveryTag, false, false); return; }
    if (job is null) { await channel.BasicNackAsync(ea.DeliveryTag, false, false); return; }
    var normalized = job.AnswerText.Trim();
    var score = normalized.Length >= 80 ? 10 : normalized.Length >= 40 ? 8 : normalized.Length >= 12 ? 6 : 3;
    await Task.Delay(TimeSpan.FromSeconds(delay));
    var graded = new SubmissionGradedEvent(Guid.NewGuid().ToString("N"), job.SubmissionId, job.AssignmentId, job.StudentId, score, "Graded", DateTimeOffset.UtcNow);
    await PublishAsync(channel, graded, routingKey);
    Console.WriteLine($"{StudentInfo.Tag} [{worker}] Da cham submission {job.SubmissionId}: score={score}. Da phat event {routingKey} EventId={graded.EventId}");
    if (duplicateMode)
    {
        await PublishAsync(channel, graded, routingKey);
        Console.WriteLine($"{StudentInfo.Tag} [{worker}] dup: phat lai EventId={graded.EventId}");
    }
    await channel.BasicAckAsync(ea.DeliveryTag, false);
};
await channel.BasicConsumeAsync(MessagingNames.GradingQueue, false, consumer);
Console.WriteLine($"{StudentInfo.Tag} Grading.Worker {worker} dang nghe; route={routingKey}; dup={duplicateMode}");
await Task.Delay(Timeout.Infinite);

static async Task PublishAsync(IChannel channel, SubmissionGradedEvent graded, string routingKey)
{
    var body = JsonSerializer.SerializeToUtf8Bytes(graded, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    await channel.BasicPublishAsync(MessagingNames.SubmissionEventsExchange, routingKey, false,
        new BasicProperties { ContentType = "application/json", MessageId = graded.EventId, Type = nameof(SubmissionGradedEvent), Persistent = true }, body);
}


