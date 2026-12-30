// ===== Bài 8 – PI 8.3 + BT3: Grading.Worker – nhận JOB rồi PHÁT SỰ KIỆN khi chấm xong =====
// BT3(1): Retry kết nối RabbitMQ lúc khởi động với exponential backoff (1, 2, 4, 8 giây) + jitter ngẫu nhiên.
// Worker KHÔNG gọi Notification.Api hay Analytics.Worker (không HTTP, không gRPC).
// Chạy: dotnet run --project src/Grading.Worker
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};

await using var connection = await ConnectWithRetryAsync(factory, rabbitMqHostName);
await using var channel = await connection.CreateChannelAsync();

// Vùng 1a: hàng đợi CÔNG VIỆC – giữ nguyên Bài 6
await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Vùng 1b: exchange SỰ KIỆN kiểu Topic (worker không khai báo hàng đợi nào của bên nhận)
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
    await Task.Delay(TimeSpan.FromSeconds(2)); // giả lập chấm 2 giây

    var gradedEvent = new SubmissionGradedEvent(
        job.SubmissionId,
        job.AssignmentId,
        job.StudentId,
        score,
        "Graded",
        DateTimeOffset.UtcNow);

    // PHÁT sự kiện TRƯỚC, ACK job SAU: nếu sập ở giữa, job được giao lại -> không mất kết quả
    await PublishGradedEventAsync(channel, gradedEvent);

    Console.WriteLine(
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da cham submission {job.SubmissionId}: score={score}. Da phat event submission.graded.");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang nghe job tai {rabbitMqHostName} va se phat event submission.graded.");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung worker.");
await Task.Delay(Timeout.InfiniteTimeSpan);

// BT3(1): Kết nối RabbitMQ có retry + exponential backoff (1, 2, 4, 8 giây) + jitter ngẫu nhiên
static async Task<IConnection> ConnectWithRetryAsync(ConnectionFactory factory, string hostName)
{
    int[] backoffSeconds = [1, 2, 4, 8];
    var totalAttempts = backoffSeconds.Length + 1; // 1 lần đầu + 4 lần thử lại

    for (var attempt = 1; attempt <= totalAttempts; attempt++)
    {
        try
        {
            var conn = await factory.CreateConnectionAsync();
            Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da ket noi RabbitMQ ({hostName}) o lan thu {attempt}.");
            return conn;
        }
        catch (Exception ex) when (attempt < totalAttempts)
        {
            var jitterMs = Random.Shared.Next(100, 500);
            var delayMs = backoffSeconds[attempt - 1] * 1000 + jitterMs;
            Console.WriteLine(
                $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Ket noi RabbitMQ ({hostName}) that bai lan {attempt}: {ex.GetType().Name}. Thu lai sau {delayMs} ms...");
            await Task.Delay(delayMs);
        }
    }

    // Lần cuối vẫn lỗi -> ném ngoại lệ để container thoát mã khác 0 (Docker restart: on-failure hoặc log lỗi PT4)
    return await factory.CreateConnectionAsync();
}

// Vùng 2: publish sự kiện vào EXCHANGE (không phải vào hàng đợi cụ thể)
static async Task PublishGradedEventAsync(IChannel channel, SubmissionGradedEvent gradedEvent)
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
