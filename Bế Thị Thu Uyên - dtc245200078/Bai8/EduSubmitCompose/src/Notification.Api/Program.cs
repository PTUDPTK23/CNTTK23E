// ===== BÆ°á»›c 7: Notification.Api â€“ HAI VAI: (1) nghe RabbitMQ, (2) Ä‘áº©y thÃ´ng bÃ¡o qua SignalR =====
// Cháº¡y: dotnet run --project src/Notification.Api   (cá»•ng 5300)
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

if (args.Contains("--health"))
{
    using var hc = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        var r = hc.GetAsync("http://localhost:8080/health").GetAwaiter().GetResult();
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch { return 1; }
}
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();

builder.Services.AddHealthChecks();
var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    status = "running"
}));

// Äá»c láº¡i thÃ´ng bÃ¡o Ä‘Ã£ nháº­n (Ä‘á»ƒ kiá»ƒm tra báº±ng requests.http)
app.MapGet("/api/submissions/{submissionId:int}/notifications", (
    int submissionId,
    NotificationStore store) =>
{
    var message = store.Get(submissionId);
    return message is null ? Results.NotFound() : Results.Ok(message);
});

app.MapHub<SubmissionHub>("/hubs/submissions");

app.MapHealthChecks("/health");
app.Run();
return 0;

// ===== MÃ£ nguá»“n 7.12: hub nhÃ³m káº¿t ná»‘i theo mÃ£ bÃ i ná»™p =====
public sealed class SubmissionHub : Hub
{
    // MÃ¡y khÃ¡ch gá»i WatchSubmission(7801) -> vÃ o nhÃ³m "submission:7801"
    public Task WatchSubmission(int submissionId)
    {
        Console.WriteLine($"{StudentInfo.Tag} Ket noi {Context.ConnectionId} theo doi {SubmissionGroups.ForSubmission(submissionId)}");
        return Groups.AddToGroupAsync(
            Context.ConnectionId,
            SubmissionGroups.ForSubmission(submissionId));
    }
}

public static class SubmissionGroups
{
    public static string ForSubmission(int submissionId) =>
        ForSubmission(submissionId.ToString());

    public static string ForSubmission(string submissionId) =>
        $"submission:{submissionId}";
}

// Kho trong bá»™ nhá»› (há»‡ thá»‘ng tháº­t: CSDL hoáº·c cache dÃ¹ng chung)
public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _items = new();

    public void Save(SubmissionGradedEvent gradedEvent)
    {
        _items[gradedEvent.SubmissionId] = new SubmissionNotification(
            gradedEvent.SubmissionId,
            gradedEvent.StudentId,
            gradedEvent.Score,
            gradedEvent.Status,
            gradedEvent.GradedAt);
    }

    public SubmissionNotification? Get(int submissionId) =>
        _items.GetValueOrDefault(submissionId);
}

// ===== MÃ£ nguá»“n 7.11: dá»‹ch vá»¥ ná»n subscribe sá»± kiá»‡n cháº¥m xong =====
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

        // (1) cÃ¹ng exchange vá»›i worker
        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        // (2) hÃ ng Ä‘á»£i RIÃŠNG, Bá»€N (durable) -> táº¯t dá»‹ch vá»¥ váº«n giá»¯ sá»± kiá»‡n chá»
        await channel.QueueDeclareAsync(
            queue: MessagingNames.NotificationQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // (3) bind vá»›i routing key submission.graded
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

            store.Save(gradedEvent);

            var notification = new SubmissionNotification(
                gradedEvent.SubmissionId,
                gradedEvent.StudentId,
                gradedEvent.Score,
                gradedEvent.Status,
                gradedEvent.GradedAt);

            // Chá»‰ nhÃ³m Ä‘ang theo dÃµi bÃ i ná»™p nÃ y má»›i nháº­n
            await hubContext.Clients
                .Group(SubmissionGroups.ForSubmission(gradedEvent.SubmissionId))
                .SendAsync("SubmissionGraded", notification, stoppingToken);

            logger.LogInformation(
                "{Tag} Nhan event submission.graded: submission {SubmissionId} score={Score} -> da gui SignalR nhom submission:{SubmissionId}",
                StudentInfo.Tag, gradedEvent.SubmissionId, gradedEvent.Score, gradedEvent.SubmissionId);

            // LÆ°u xong má»›i ack
            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false,
                cancellationToken: stoppingToken);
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
