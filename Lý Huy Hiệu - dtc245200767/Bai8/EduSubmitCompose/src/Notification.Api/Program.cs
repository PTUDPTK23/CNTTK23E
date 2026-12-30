// ===== Bài 8 – Notification.Api (từ Bài 7, đã thêm /health và machine) =====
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
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();
app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api (Bai 8)",
    student = StudentInfo.Mssv,
    machine = Environment.MachineName
}));

app.MapGet("/api/submissions/{id:int}/notifications", (int id, NotificationStore store) =>
{
    var evt = store.Get(id);
    return evt is not null
        ? Results.Ok(evt)
        : Results.NotFound(new { error = $"Chua co ket qua cham cho submission {id}" });
});

app.MapHub<SubmissionsHub>("/hubs/submissions");

app.Run();
return 0;

public sealed class SubmissionsHub : Hub
{
    public Task SubscribeSubmission(int submissionId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, $"submission:{submissionId}");
}

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionGradedEvent> _graded = new();

    public void Save(SubmissionGradedEvent evt) => _graded[evt.SubmissionId] = evt;
    public SubmissionGradedEvent? Get(int submissionId) => _graded.TryGetValue(submissionId, out var evt) ? evt : null;
}

public sealed class RabbitMqGradedEventSubscriber(
    IConfiguration configuration,
    NotificationStore store,
    IHubContext<SubmissionsHub> hubContext,
    ILogger<RabbitMqGradedEventSubscriber> logger) : BackgroundService
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";
    private IConnection? _connection;
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
            ClientProvidedName = $"Notification.Api-{StudentInfo.Mssv}"
        };

        logger.LogInformation("{Tag} Notification.Api ket noi RabbitMQ tai {HostName}...", StudentInfo.Tag, _hostName);

        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await _channel.ExchangeDeclareAsync(
            exchange: EduSubmitTopology.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await _channel.QueueDeclareAsync(
            queue: EduSubmitTopology.NotificationGradedQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await _channel.QueueBindAsync(
            queue: EduSubmitTopology.NotificationGradedQueue,
            exchange: EduSubmitTopology.SubmissionEventsExchange,
            routingKey: EduSubmitTopology.GradedRoutingKey,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
            if (evt is not null)
            {
                store.Save(evt);
                logger.LogInformation("{Tag} Nhan su kien cham xong submission #{SubmissionId}, score={Score}",
                    StudentInfo.Tag, evt.SubmissionId, evt.Score);

                await hubContext.Clients
                    .Group($"submission:{evt.SubmissionId}")
                    .SendAsync("SubmissionGraded", evt, stoppingToken);
            }

            await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        };

        await _channel.BasicConsumeAsync(
            queue: EduSubmitTopology.NotificationGradedQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("{Tag} Notification.Api dang lang nghe queue {Queue}",
            StudentInfo.Tag, EduSubmitTopology.NotificationGradedQueue);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        await base.StopAsync(cancellationToken);
    }
}
