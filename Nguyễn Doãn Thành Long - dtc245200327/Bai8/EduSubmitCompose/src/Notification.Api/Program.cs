// Notification.Api: nhận sự kiện từ RabbitMQ và đẩy thông báo tới máy khách qua SignalR
// Chạy tay: dotnet run --project src/Notification.Api (cổng 5300)
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// ---- Bài 8: chế độ tự khám cho HEALTHCHECK của Docker (image aspnet không có curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();
builder.Services.AddHealthChecks(); // Bài 8

var app = builder.Build();
app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    machine = Environment.MachineName,
    status = "running"
}));

app.MapGet("/api/submissions/{submissionId:int}/notifications", (int submissionId, NotificationStore store) =>
{
    var message = store.Get(submissionId);
    return message is null ? Results.NotFound() : Results.Ok(message);
});

app.MapHub<SubmissionHub>("/hubs/submissions");

app.Run();
return 0;

// Hub nhóm kết nối theo mã bài nộp
public sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(int submissionId)
    {
        var group = SubmissionGroups.ForSubmission(submissionId);
        Console.WriteLine($"{StudentInfo.Tag} Ket noi {Context.ConnectionId} theo doi {group}");
        return Groups.AddToGroupAsync(Context.ConnectionId, group);
    }
}

public static class SubmissionGroups
{
    public static string ForSubmission(int submissionId) => $"submission:{submissionId}";
}

// Kho trong bộ nhớ (hệ thống thật: CSDL hoặc cache dùng chung)
public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _items = new();

    public void Save(SubmissionNotification notification) => _items[notification.SubmissionId] = notification;

    public SubmissionNotification? Get(int submissionId) => _items.GetValueOrDefault(submissionId);
}

// Dịch vụ nền nhận sự kiện chấm xong
public sealed class RabbitMqGradedEventSubscriber(
    IConfiguration configuration,
    NotificationStore store,
    IHubContext<SubmissionHub> hubContext,
    ILogger<RabbitMqGradedEventSubscriber> logger) : BackgroundService
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            ClientProvidedName = $"Notification.Api-{StudentInfo.Mssv}"
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        // Hàng đợi riêng, bền: tắt dịch vụ vẫn giữ sự kiện chờ
        await channel.QueueDeclareAsync(
            queue: MessagingNames.NotificationQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.QueueBindAsync(
            queue: MessagingNames.NotificationQueue,
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionGradedRoutingKey,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
            var gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);

            if (gradedEvent is null)
            {
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            var notification = new SubmissionNotification(
                gradedEvent.SubmissionId, gradedEvent.StudentId, gradedEvent.Score, gradedEvent.Status, gradedEvent.GradedAt);
            store.Save(notification);

            // Chỉ nhóm đang theo dõi bài nộp này mới nhận
            await hubContext.Clients
                .Group(SubmissionGroups.ForSubmission(gradedEvent.SubmissionId))
                .SendAsync("SubmissionGraded", notification, stoppingToken);

            logger.LogInformation(
                "{Tag} Nhan event submission.graded: submission {SubmissionId} score={Score} -> da gui SignalR",
                StudentInfo.Tag, gradedEvent.SubmissionId, gradedEvent.Score);

            // Lưu + đẩy xong mới ack
            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("{Tag} Notification.Api dang nghe event {RoutingKey}",
            StudentInfo.Tag, MessagingNames.SubmissionGradedRoutingKey);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
