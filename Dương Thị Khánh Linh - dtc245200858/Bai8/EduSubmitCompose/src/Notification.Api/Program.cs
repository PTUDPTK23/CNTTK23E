using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true" ? "http://0.0.0.0:8080" : "http://localhost:5300");
builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();
var app = builder.Build();
app.MapGet("/health", () => Results.Ok(new { status = "Healthy", student = StudentInfo.Mssv, machine = Environment.MachineName }));
app.MapGet("/", () => Results.Ok(new { service = "Notification.Api", student = StudentInfo.Mssv, status = "running" }));
app.MapGet("/api/submissions/{submissionId:int}/notifications", (int submissionId, NotificationStore store) =>
    store.Get(submissionId) is { } notification ? Results.Ok(notification) : Results.NotFound());
app.MapHub<SubmissionHub>("/hubs/submissions");
app.Run();
return 0;

public sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(int submissionId)
    {
        Console.WriteLine($"{StudentInfo.Tag} SignalR connection {Context.ConnectionId} watching submission {submissionId}");
        return Groups.AddToGroupAsync(Context.ConnectionId, $"submission:{submissionId}");
    }
}

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _items = new();
    private readonly ConcurrentDictionary<string, byte> _eventIds = new();
    public bool TrySave(SubmissionGradedEvent gradedEvent)
    {
        if (!_eventIds.TryAdd(gradedEvent.EventId, 0)) return false;
        _items[gradedEvent.SubmissionId] = new SubmissionNotification(gradedEvent.SubmissionId, gradedEvent.StudentId, gradedEvent.Score, gradedEvent.Status, gradedEvent.GradedAt);
        return true;
    }
    public SubmissionNotification? Get(int id) => _items.GetValueOrDefault(id);
}

public sealed class RabbitMqGradedEventSubscriber(IConfiguration configuration, NotificationStore store, IHubContext<SubmissionHub> hub, ILogger<RabbitMqGradedEventSubscriber> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = configuration["RabbitMq:HostName"] ?? "localhost", ClientProvidedName = $"Notification.Api-{StudentInfo.Mssv}" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange, ExchangeType.Topic, true, false, null, cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(MessagingNames.NotificationQueue, true, false, false, null, cancellationToken: stoppingToken);
        await channel.QueueBindAsync(MessagingNames.NotificationQueue, MessagingNames.SubmissionEventsExchange, MessagingNames.SubmissionGradedRoutingKey, cancellationToken: stoppingToken);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            SubmissionGradedEvent? graded;
            try { graded = JsonSerializer.Deserialize<SubmissionGradedEvent>(Encoding.UTF8.GetString(ea.Body.Span), new JsonSerializerOptions(JsonSerializerDefaults.Web)); }
            catch (JsonException) { await channel.BasicNackAsync(ea.DeliveryTag, false, false, stoppingToken); return; }
            if (graded is null) { await channel.BasicNackAsync(ea.DeliveryTag, false, false, stoppingToken); return; }
            if (!store.TrySave(graded))
            {
                logger.LogInformation("{Tag} Bo qua trung lap EventId={EventId}", StudentInfo.Tag, graded.EventId);
                await channel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
                return;
            }
            var notification = store.Get(graded.SubmissionId)!;
            await hub.Clients.Group($"submission:{graded.SubmissionId}").SendAsync("SubmissionGraded", notification, stoppingToken);
            logger.LogInformation("{Tag} Nhan event submission.graded: submission {SubmissionId} score={Score} EventId={EventId} -> gui SignalR", StudentInfo.Tag, graded.SubmissionId, graded.Score, graded.EventId);
            await channel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
        };
        await channel.BasicConsumeAsync(MessagingNames.NotificationQueue, false, consumer, stoppingToken);
        logger.LogInformation("{Tag} dang nghe {Exchange} / {RoutingKey} qua queue {Queue}", StudentInfo.Tag, MessagingNames.SubmissionEventsExchange, MessagingNames.SubmissionGradedRoutingKey, MessagingNames.NotificationQueue);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
