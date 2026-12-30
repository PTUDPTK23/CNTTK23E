using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost",
    ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"
};
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange, ExchangeType.Topic, durable: true);
await channel.QueueDeclareAsync(MessagingNames.AnalyticsQueue, durable: true, exclusive: false, autoDelete: false);
await channel.QueueBindAsync(MessagingNames.AnalyticsQueue,
    MessagingNames.SubmissionEventsExchange, MessagingNames.SubmissionGradedRoutingKey);

// Mỗi mã bài chỉ được tính một lần trong phiên thống kê.
var seen = new HashSet<int>();
long sum = 0;
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    var grade = JsonSerializer.Deserialize<SubmissionGradedEvent>(delivery.Body.Span);
    if (grade is null)
    {
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
        return;
    }
    if (seen.Add(grade.SubmissionId))
    {
        sum += grade.Score;
        Console.WriteLine($"{StudentInfo.Tag} Analytics: submission {grade.SubmissionId}, score={grade.Score}, da cham {seen.Count} bai, diem TB={(double)sum / seen.Count:F2}");
    }
    await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
};
await channel.BasicConsumeAsync(MessagingNames.AnalyticsQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"{StudentInfo.Tag} Dang nghe RabbitMQ: {MessagingNames.SubmissionGradedRoutingKey}");
await Task.Delay(Timeout.InfiniteTimeSpan);
