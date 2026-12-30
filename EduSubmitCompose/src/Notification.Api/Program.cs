using System.Collections.Concurrent;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

if (args.Contains("--health"))
{
    var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080";
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var r = await probe.GetAsync($"http://localhost:{port}/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<GradedEventConsumer>();

var app = builder.Build();
var rabbitHost = builder.Configuration["RabbitMq:HostName"] ?? "localhost";

app.MapHealthChecks("/health");

app.MapGet("/", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    service = "Notification.Api",
    machine = Environment.MachineName,
    rabbitHost
}));

app.MapGet("/api/submissions/{id:int}/notifications", (int id, NotificationStore store) =>
{
    var ev = store.Get(id);
    return ev is not null
        ? Results.Ok(ev)
        : Results.NotFound(new { error = $"Chua co thong bao cho submission {id}" });
});

app.MapHub<SubmissionsHub>("/hubs/submissions");

app.Run();
return 0;

public sealed class SubmissionsHub : Hub
{
    public async Task SubscribeSubmission(int submissionId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"submission:{submissionId}");
    }
}

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<Guid, byte> _seenEvents = new();
    private readonly ConcurrentDictionary<int, SubmissionGradedEvent> _notifications = new();

    public bool TryStore(SubmissionGradedEvent ev)
    {
        if (!_seenEvents.TryAdd(ev.EventId, 1))
            return false;
        _notifications[ev.SubmissionId] = ev;
        return true;
    }

    public SubmissionGradedEvent? Get(int submissionId)
        => _notifications.TryGetValue(submissionId, out var ev) ? ev : null;
}

public sealed class GradedEventConsumer(
    IConfiguration configuration,
    NotificationStore store,
    IHubContext<SubmissionsHub> hub,
    ILogger<GradedEventConsumer> logger) : BackgroundService
{
    private IConnection? _connection;
    private IChannel? _channel;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        var rabbitHost = configuration["RabbitMq:HostName"] ?? "localhost";
        var factory = new ConnectionFactory
        {
            HostName = rabbitHost,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
            ClientProvidedName = $"Notification.Api-{StudentInfo.Mssv}"
        };

        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await _channel.ExchangeDeclareAsync(
            exchange: RabbitMqNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            cancellationToken: cancellationToken);

        await _channel.QueueDeclareAsync(
            queue: RabbitMqNames.NotificationsQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await _channel.QueueBindAsync(
            queue: RabbitMqNames.NotificationsQueue,
            exchange: RabbitMqNames.SubmissionEventsExchange,
            routingKey: RabbitMqNames.SubmissionGradedRoutingKey,
            cancellationToken: cancellationToken);

        logger.LogInformation("{Tag} Notification.Api da ket noi RabbitMQ ({Host}) va lang nghe queue {Queue}",
            StudentInfo.Tag, rabbitHost, RabbitMqNames.NotificationsQueue);

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_channel is null) return;

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var ev = JsonSerializer.Deserialize<SubmissionGradedEvent>(ea.Body.Span);
            if (ev is not null && store.TryStore(ev))
            {
                var groupName = $"submission:{ev.SubmissionId}";
                await hub.Clients.Group(groupName).SendAsync("SubmissionGraded", ev, stoppingToken);
                logger.LogInformation(
                    "{Tag} Nhan event submission.graded: submission {SubmissionId} score={Score} -> da gui SignalR nhom {Group}",
                    StudentInfo.Tag, ev.SubmissionId, ev.Score, groupName);
            }
            await _channel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
        };

        await _channel.BasicConsumeAsync(
            queue: RabbitMqNames.NotificationsQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        await base.StopAsync(cancellationToken);
    }
}
