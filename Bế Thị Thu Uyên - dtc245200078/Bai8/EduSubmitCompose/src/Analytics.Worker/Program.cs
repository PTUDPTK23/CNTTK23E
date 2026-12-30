using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"
};

IConnection? connection = null;
var retryDelaysSec = new[] { 1, 2, 4, 8, 16 };
var rng = Random.Shared;

for (var attempt = 0; attempt < retryDelaysSec.Length; attempt++)
{
    try
    {
        connection = await factory.CreateConnectionAsync();
        break;
    }
    catch (Exception ex) when (attempt < retryDelaysSec.Length - 1)
    {
        var waitMs = retryDelaysSec[attempt] * 1000 + rng.Next(0, 500);
        Console.WriteLine($"[{StudentInfo.Mssv}] Analytics.Worker doi RabbitMQ (lan {attempt + 1}/{retryDelaysSec.Length}): {ex.Message}");
        await Task.Delay(waitMs);
    }
}

connection ??= await factory.CreateConnectionAsync();
await using var _ = connection;
await using var channel = await connection.CreateChannelAsync();

const string analyticsQueue = "edusubmit.analytics.submissions";

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

await channel.QueueDeclareAsync(
    queue: analyticsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false);

await channel.QueueBindAsync(
    queue: analyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: "#");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var payload = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
    Console.WriteLine($"[{StudentInfo.Mssv}] Analytics nhan ({eventArgs.RoutingKey}): {payload}");
    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(queue: analyticsQueue, autoAck: false, consumer: consumer);

Console.WriteLine($"[{StudentInfo.Mssv}] Analytics.Worker dang nghe exchange {MessagingNames.SubmissionEventsExchange} qua queue {analyticsQueue}.");
await Task.Delay(Timeout.Infinite);