using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = hostName };
await using var connection =
    await factory.CreateConnectionAsync("Notification.Worker");
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    MessagingNames.SubmissionGradedExchange,
    type: ExchangeType.Fanout,
    durable: true,
    autoDelete: false);
await channel.QueueDeclareAsync(
    MessagingNames.NotificationQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);
await channel.QueueBindAsync(
    MessagingNames.NotificationQueue,
    MessagingNames.SubmissionGradedExchange,
    routingKey: string.Empty);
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
        var graded = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
        if (graded is null)
        {
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: false);
            return;
        }

        Console.WriteLine(
            $"[Notification] submission {graded.SubmissionId} " +
            $"student={graded.StudentId} score={graded.Score} " +
            $"gradedBy={graded.GradedBy}");
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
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
            $"[Notification] Loi tam thoi: {exception.Message}");
        await channel.BasicNackAsync(
            delivery.DeliveryTag,
            multiple: false,
            requeue: true);
    }
};

await channel.BasicConsumeAsync(
    MessagingNames.NotificationQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine(
    $"Dang lang nghe queue {MessagingNames.NotificationQueue}.");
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
