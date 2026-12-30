using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
    ?? "localhost";
var userName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "guest";
var password = Environment.GetEnvironmentVariable("RABBITMQ_PASSWORD") ?? "guest";
var clientName = StudentInfo.ClientName("Analytics.Worker");

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang dung an toan...");
    cts.Cancel();
};

var factory = new ConnectionFactory
{
    HostName = hostName,
    UserName = userName,
    Password = password,
    ClientProvidedName = clientName,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
};

await using var connection = await factory.CreateConnectionAsync(cts.Token);
await using var channel = await connection.CreateChannelAsync(cancellationToken: cts.Token);

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    cancellationToken: cts.Token);

await channel.QueueDeclareAsync(
    queue: MessagingNames.AnalyticsGradedQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null,
    cancellationToken: cts.Token);

await channel.QueueBindAsync(
    queue: MessagingNames.AnalyticsGradedQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionGradedRoutingKey,
    arguments: null,
    cancellationToken: cts.Token);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: cts.Token);

var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    PropertyNameCaseInsensitive = true
};

var totalCount = 0;
var totalScore = 0;

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var rawJson = Encoding.UTF8.GetString(ea.Body.ToArray());
    SubmissionGradedEvent? evt;
    try
    {
        evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(rawJson, jsonOptions);
        if (evt is null || evt.SubmissionId <= 0)
            throw new JsonException("SubmissionGradedEvent khong hop le.");
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"{StudentInfo.Tag} [Analytics NACK] Du lieu hong: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    totalCount++;
    totalScore += evt.Score;
    var avg = (double)totalScore / totalCount;

    Console.WriteLine(
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Analytics: submission {evt.SubmissionId} score={evt.Score} | da cham {totalCount} bai, diem TB {avg:F2}");

    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.AnalyticsGradedQueue,
    autoAck: false,
    consumer: consumer,
    cancellationToken: cts.Token);

Console.WriteLine(
    $"{StudentInfo.Tag} Analytics.Worker dang nghe {MessagingNames.SubmissionGradedRoutingKey} (queue '{MessagingNames.AnalyticsGradedQueue}')...");

try { await Task.Delay(Timeout.Infinite, cts.Token); } catch (OperationCanceledException) { }
