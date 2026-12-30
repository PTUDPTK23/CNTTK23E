using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = hostName,
    AutomaticRecoveryEnabled = true
};

using var connection = factory.CreateConnection($"Grading.Worker-{StudentInfo.Mssv}");
using var channel = connection.CreateModel();

channel.QueueDeclare(
    queue: MessagingTopology.GradingJobsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false);

channel.ExchangeDeclare(
    exchange: MessagingTopology.EventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker da ket noi RabbitMQ '{hostName}', dang nghe '{MessagingTopology.GradingJobsQueue}'...");

var consumer = new EventingBasicConsumer(channel);
consumer.Received += (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.ToArray());
    var job = JsonSerializer.Deserialize<GradingJobMessage>(json);
    if (job is null)
    {
        channel.BasicAck(ea.DeliveryTag, multiple: false);
        return;
    }

    // Giả lập thời gian chấm ~2 giây
    Thread.Sleep(2000);

    var score = Math.Clamp(6 + (job.AnswerText?.Length ?? 0) % 5, 6, 10);
    var ev = new SubmissionGradedEvent(
        EventId: Guid.NewGuid(),
        SubmissionId: job.SubmissionId,
        AssignmentId: job.AssignmentId,
        StudentId: job.StudentId,
        Score: score,
        Status: "Graded",
        GradedAt: DateTimeOffset.UtcNow);

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(ev));
    var props = channel.CreateBasicProperties();
    props.Persistent = true;
    props.ContentType = "application/json";

    channel.BasicPublish(
        exchange: MessagingTopology.EventsExchange,
        routingKey: MessagingTopology.SubmissionGradedRoutingKey,
        basicProperties: props,
        body: body);

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da cham submission {job.SubmissionId}: score={score}. Da phat event {MessagingTopology.SubmissionGradedRoutingKey}.");
    channel.BasicAck(ea.DeliveryTag, multiple: false);
};

channel.BasicConsume(queue: MessagingTopology.GradingJobsQueue, autoAck: false, consumer: consumer);

var exitEvent = new ManualResetEventSlim(false);
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    exitEvent.Set();
};
AppDomain.CurrentDomain.ProcessExit += (_, _) => exitEvent.Set();
exitEvent.Wait();
