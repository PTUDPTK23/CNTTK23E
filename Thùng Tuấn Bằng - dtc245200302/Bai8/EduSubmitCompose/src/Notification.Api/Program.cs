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
builder.Services.AddHealthChecks();   // Bài 8 – Mã nguồn 8.8

var app = builder.Build();
app.MapHealthChecks("/health");       // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    machine = Environment.MachineName
}));

app.MapGet("/api/submissions/{id:int}/notifications", (int id, NotificationStore store) =>
{
    return store.TryGet(id, out var ev)
        ? Results.Ok(ev)
        : Results.NotFound(new { message = $"Chua co thong bao cham diem cho submission {id}" });
});

app.MapHub<SubmissionsHub>("/hubs/submissions");

app.Run();
return 0;

public sealed class SubmissionsHub : Hub
{
    public async Task WatchSubmission(int submissionId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"submission:{submissionId}");
    }
}

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionGradedEvent> _bySubmission = new();
    private readonly ConcurrentDictionary<Guid, byte> _seenEvents = new();

    public bool TryAddEvent(SubmissionGradedEvent ev)
    {
        if (!_seenEvents.TryAdd(ev.EventId, 0))
            return false;

        _bySubmission[ev.SubmissionId] = ev;
        return true;
    }

    public bool TryGet(int submissionId, out SubmissionGradedEvent? ev) =>
        _bySubmission.TryGetValue(submissionId, out ev);
}

public sealed class RabbitMqGradedEventSubscriber(
    IConfiguration configuration,
    NotificationStore store,
    IHubContext<SubmissionsHub> hub,
    ILogger<RabbitMqGradedEventSubscriber> logger) : BackgroundService
{
    private IConnection? _connection;
    private IModel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hostName = configuration["RabbitMq:HostName"] ?? "localhost";
        var factory = new ConnectionFactory
        {
            HostName = hostName,
            AutomaticRecoveryEnabled = true
        };

        _connection = factory.CreateConnection($"Notification.Api-{StudentInfo.Mssv}");
        _channel = _connection.CreateModel();
        _channel.ExchangeDeclare(
            exchange: MessagingTopology.EventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false);
        _channel.QueueDeclare(
            queue: MessagingTopology.NotificationQueue,
            durable: true,
            exclusive: false,
            autoDelete: false);
        _channel.QueueBind(
            queue: MessagingTopology.NotificationQueue,
            exchange: MessagingTopology.EventsExchange,
            routingKey: MessagingTopology.SubmissionGradedRoutingKey);

        var consumer = new EventingBasicConsumer(_channel);
        consumer.Received += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                var ev = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
                if (ev is not null && store.TryAddEvent(ev))
                {
                    var group = $"submission:{ev.SubmissionId}";
                    await hub.Clients.Group(group).SendAsync("SubmissionGraded", ev, stoppingToken);
                    logger.LogInformation("{Tag} Nhan event submission.graded: submission {Id} score={Score} -> da gui SignalR nhom {Group}",
                        StudentInfo.Tag, ev.SubmissionId, ev.Score, group);
                }

                _channel?.BasicAck(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "{Tag} Loi xu ly event submission.graded", StudentInfo.Tag);
                _channel?.BasicNack(ea.DeliveryTag, multiple: false, requeue: true);
            }
        };

        _channel.BasicConsume(queue: MessagingTopology.NotificationQueue, autoAck: false, consumer: consumer);
        logger.LogInformation("{Tag} Notification.Api dang nghe {Queue} tren RabbitMQ '{Host}'",
            StudentInfo.Tag, MessagingTopology.NotificationQueue, hostName);

        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) { }
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
        base.Dispose();
    }
}
