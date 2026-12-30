using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var mssv = StudentInfo.Mssv;
var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost",
    ClientProvidedName = $"Analytics.Worker-{mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange, ExchangeType.Topic, true, false);
await channel.QueueDeclareAsync(MessagingNames.AnalyticsQueue, true, false, false);
await channel.QueueBindAsync(
    MessagingNames.AnalyticsQueue,
    MessagingNames.SubmissionEventsExchange,
    MessagingNames.SubmissionGradedRoutingKey);

var received = 0;
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    try
    {
        var graded = JsonSerializer.Deserialize<SubmissionGradedEvent>(Encoding.UTF8.GetString(delivery.Body.Span));
        if (graded is null)
        {
            await channel.BasicNackAsync(delivery.DeliveryTag, false, false);
            return;
        }

        received++;
        Console.WriteLine($"[{mssv}] Analytics.Worker received submission {graded.SubmissionId}; status={graded.Status}; total={received}.");
        await channel.BasicAckAsync(delivery.DeliveryTag, false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"[{mssv}] Invalid grading event: {ex.Message}");
        await channel.BasicNackAsync(delivery.DeliveryTag, false, false);
    }
};

await channel.BasicConsumeAsync(MessagingNames.AnalyticsQueue, false, consumer);
Console.WriteLine($"[{mssv}] Analytics.Worker bound {MessagingNames.AnalyticsQueue} to {MessagingNames.SubmissionEventsExchange}:{MessagingNames.SubmissionGradedRoutingKey}.");
await Task.Delay(Timeout.InfiniteTimeSpan);
