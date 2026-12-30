using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// Vung 0: Tu kham suc khoe cho Docker HEALTHCHECK (thay cho curl)
if (args.Contains("--health"))
{
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';')[0] ?? "8080";
        var r = await probe.GetAsync($"http://localhost:{port}/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: true, reloadOnChange: true)
    .AddEnvironmentVariables();

builder.Services.AddHealthChecks();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddSignalR();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();

var app = builder.Build();

// Ca 2: /health
app.MapHealthChecks("/health");

// Ca 3: GET / tra thong tin service, MSSV va machine (ten container)
app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    fullName = StudentInfo.FullName,
    machine = Environment.MachineName,
    queue = MessagingNames.NotificationQueue,
    exchange = MessagingNames.SubmissionEventsExchange,
    routingKey = MessagingNames.SubmissionGradedRoutingKey,
    hub = "/hubs/submissions",
    status = "running"
}));

// Ca 5: GET /api/submissions/{submissionId}/notifications
app.MapGet("/api/submissions/{submissionId:int}/notifications", (int submissionId, NotificationStore store) =>
{
    if (!store.TryGet(submissionId, out var notification) || notification is null)
    {
        return Results.NotFound(new
        {
            student = StudentInfo.Mssv,
            error = "NOTIFICATION_NOT_FOUND",
            message = $"Chua co thong bao cham bai cho SubmissionId = #{submissionId}"
        });
    }

    return Results.Ok(notification);
});

app.MapHub<SubmissionHub>("/hubs/submissions");

await app.RunAsync();
return 0;

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _items = new();

    public void Save(SubmissionNotification notification) =>
        _items[notification.SubmissionId] = notification;

    public bool TryGet(int submissionId, out SubmissionNotification? notification) =>
        _items.TryGetValue(submissionId, out notification);
}

public sealed class SubmissionHub : Hub
{
    private readonly ILogger<SubmissionHub> _logger;

    public SubmissionHub(ILogger<SubmissionHub> logger) => _logger = logger;

    public static string GroupName(int submissionId) => $"submission:{submissionId}";

    public async Task WatchSubmission(int submissionId)
    {
        var group = GroupName(submissionId);
        await Groups.AddToGroupAsync(Context.ConnectionId, group);
        _logger.LogInformation(
            "{Tag} SubmissionHub: Connection {ConnId} dang theo doi nhom '{Group}'.",
            StudentInfo.Tag, Context.ConnectionId[..Math.Min(8, Context.ConnectionId.Length)], group);
    }
}

public sealed class RabbitMqGradedEventSubscriber : BackgroundService
{
    private readonly IConfiguration _config;
    private readonly NotificationStore _store;
    private readonly IHubContext<SubmissionHub> _hubContext;
    private readonly ILogger<RabbitMqGradedEventSubscriber> _logger;
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqGradedEventSubscriber(
        IConfiguration config,
        NotificationStore store,
        IHubContext<SubmissionHub> hubContext,
        ILogger<RabbitMqGradedEventSubscriber> logger)
    {
        _config = config;
        _store = store;
        _hubContext = hubContext;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName")
            ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
            ?? _config["RabbitMq:HostName"]
            ?? "localhost";
        var userName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "guest";
        var password = Environment.GetEnvironmentVariable("RABBITMQ_PASSWORD") ?? "guest";
        var clientName = StudentInfo.ClientName("Notification.Api");

        var factory = new ConnectionFactory
        {
            HostName = hostName,
            UserName = userName,
            Password = password,
            ClientProvidedName = clientName,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await _channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await _channel.QueueDeclareAsync(
            queue: MessagingNames.NotificationQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await _channel.QueueBindAsync(
            queue: MessagingNames.NotificationQueue,
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionGradedRoutingKey,
            arguments: null,
            cancellationToken: stoppingToken);

        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var rawJson = Encoding.UTF8.GetString(ea.Body.ToArray());
            SubmissionGradedEvent? evt;
            try
            {
                evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(rawJson, _jsonOptions);
                if (evt is null || evt.SubmissionId <= 0)
                    throw new JsonException("SubmissionGradedEvent khong hop le.");
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(
                    "{Tag} [NACK requeue=false] Su kien JSON hong: {Error}",
                    StudentInfo.Tag, ex.Message);
                await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            var notification = new SubmissionNotification(
                SubmissionId: evt.SubmissionId,
                AssignmentId: evt.AssignmentId,
                StudentId: evt.StudentId,
                Score: evt.Score,
                Status: evt.Status,
                GradedAt: evt.GradedAt,
                Message: $"Bai nop #{evt.SubmissionId} cua {evt.StudentId} da cham xong: {evt.Score}/10 ({evt.Status}).");

            _store.Save(notification);

            var group = SubmissionHub.GroupName(evt.SubmissionId);
            await _hubContext.Clients.Group(group).SendAsync("SubmissionGraded", notification, stoppingToken);

            _logger.LogInformation(
                "{Tag} Nhan event submission.graded: submission {Id} score={Score} -> da gui SignalR nhom {Group}",
                StudentInfo.Tag, evt.SubmissionId, evt.Score, group);

            await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        };

        await _channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation(
            "{Tag} Notification.Api dang lang nghe queue '{Queue}' (bind '{Key}' <- '{Exchange}').",
            StudentInfo.Tag, MessagingNames.NotificationQueue, MessagingNames.SubmissionGradedRoutingKey, MessagingNames.SubmissionEventsExchange);

        try { await Task.Delay(Timeout.Infinite, stoppingToken); } catch (OperationCanceledException) { }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null) { try { await _channel.DisposeAsync(); } catch { } }
        if (_connection is not null) { try { await _connection.DisposeAsync(); } catch { } }
        await base.StopAsync(cancellationToken);
    }
}
