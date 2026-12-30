using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = Host.CreateApplicationBuilder(args);
var rabbitHost = builder.Configuration["RabbitMq:HostName"] ?? "localhost";

// Ket noi RabbitMQ truc tiep luc khoi dong (khong nuot loi -> phuc vu thi nghiem PT4 Exited khi sai host localhost)
// Bat AutomaticRecoveryEnabled de tu ket noi lai khi RabbitMQ khoi dong lai (PT3)
var factory = new ConnectionFactory
{
    HostName = rabbitHost,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};

var connection = await factory.CreateConnectionAsync();
var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: RabbitMqNames.GradingJobsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false);

await channel.ExchangeDeclareAsync(
    exchange: RabbitMqNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker da ket noi RabbitMQ ({rabbitHost}). Cho job trong {RabbitMqNames.GradingJobsQueue}...");

builder.Services.AddSingleton(connection);
builder.Services.AddSingleton(channel);
builder.Services.AddHostedService<GradingConsumerService>();

var host = builder.Build();
await host.RunAsync();

public sealed class GradingConsumerService(
    IChannel channel,
    IConnection connection,
    ILogger<GradingConsumerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var job = JsonSerializer.Deserialize<SubmissionJob>(ea.Body.Span);
            if (job is not null)
            {
                await Task.Delay(2000, stoppingToken);
                var score = (job.SubmissionId % 3) switch
                {
                    0 => 6,
                    1 => 8,
                    _ => 9
                };

                var ev = new SubmissionGradedEvent(
                    Guid.NewGuid(),
                    job.SubmissionId,
                    job.StudentId,
                    job.AssignmentId,
                    score,
                    "Graded",
                    DateTimeOffset.UtcNow);

                var evBody = JsonSerializer.SerializeToUtf8Bytes(ev);
                var props = new BasicProperties
                {
                    Persistent = true,
                    ContentType = "application/json"
                };

                await channel.BasicPublishAsync(
                    exchange: RabbitMqNames.SubmissionEventsExchange,
                    routingKey: RabbitMqNames.SubmissionGradedRoutingKey,
                    mandatory: false,
                    basicProperties: props,
                    body: evBody,
                    cancellationToken: stoppingToken);

                logger.LogInformation(
                    "{Tag} [{Time}] Da cham submission {SubmissionId}: score={Score}. Da phat event submission.graded.",
                    StudentInfo.Tag, DateTime.Now.ToString("HH:mm:ss"), job.SubmissionId, score);
            }

            await channel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
        };

        await channel.BasicConsumeAsync(
            queue: RabbitMqNames.GradingJobsQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Graceful stop
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await channel.DisposeAsync();
        await connection.DisposeAsync();
        await base.StopAsync(cancellationToken);
    }
}
