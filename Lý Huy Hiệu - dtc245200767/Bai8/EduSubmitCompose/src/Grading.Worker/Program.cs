// ===== Bài 8 – Grading.Worker (từ Bài 7) =====
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker bat dau tren may {Environment.MachineName}, RabbitMQ={hostName}");

var factory = new ConnectionFactory
{
    HostName = hostName,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: EduSubmitTopology.GradingJobsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.ExchangeDeclareAsync(
    exchange: EduSubmitTopology.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.ToArray());
    var job = JsonSerializer.Deserialize<SubmissionJob>(json);
    if (job is not null)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {StudentInfo.Tag} Dang cham submission #{job.SubmissionId} (student={job.StudentId})...");
        await Task.Delay(2000); // giả lập thời gian chấm bài

        var score = 8;
        var evt = new SubmissionGradedEvent(
            job.SubmissionId,
            job.AssignmentId,
            job.StudentId,
            score,
            "Graded",
            $"Bai lam hop le, cham xong luc {DateTime.Now:HH:mm:ss}",
            DateTimeOffset.UtcNow);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evt));
        var props = new BasicProperties { Persistent = true, ContentType = "application/json" };

        await channel.BasicPublishAsync(
            exchange: EduSubmitTopology.SubmissionEventsExchange,
            routingKey: EduSubmitTopology.GradedRoutingKey,
            mandatory: false,
            basicProperties: props,
            body: body);

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {StudentInfo.Tag} Da cham xong submission #{job.SubmissionId}, score={score}");
    }

    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: EduSubmitTopology.GradingJobsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang cho job trong queue {EduSubmitTopology.GradingJobsQueue}...");

using var stop = new ManualResetEventSlim(false);
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Set(); };
AppDomain.CurrentDomain.ProcessExit += (_, _) => stop.Set();
stop.Wait();

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang dung. Tam biet!");
