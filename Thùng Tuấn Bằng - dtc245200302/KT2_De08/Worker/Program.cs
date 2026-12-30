using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<MaterialsWorkerService>();

using var host = builder.Build();
await host.RunAsync();

sealed class MaterialsWorkerService : BackgroundService
{
    private const string QueueName = "workshop.materials";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly string _rabbitHost;

    public MaterialsWorkerService(IConfiguration configuration)
    {
        _rabbitHost = configuration["RabbitMQ:HostName"]
            ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
            ?? "localhost";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _rabbitHost
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // Yeu cau 7: Khai bao queue truoc khi consume de worker khoi dong truoc server gRPC duoc
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var rawMessage = Encoding.UTF8.GetString(ea.Body.ToArray());

            try
            {
                var slip = JsonSerializer.Deserialize<MaterialSlipMessage>(rawMessage, JsonOptions);
                if (slip is null
                    || string.IsNullOrWhiteSpace(slip.SlipId)
                    || string.IsNullOrWhiteSpace(slip.ItemCode)
                    || slip.Quantity < 1)
                {
                    Console.Error.WriteLine($"[LOI] Noi dung phieu khong hop le. Reject (requeue=false): {rawMessage}");
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                    return;
                }

                // Yeu cau 8: Ghi mot dong ra console cho moi phieu
                Console.WriteLine($"[PHIEU] Ma phieu: {slip.SlipId} | Ma mat hang: {slip.ItemCode} | So luong: {slip.Quantity}");

                // Yeu cau 10: Chi gui ack sau khi ghi xong
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (JsonException ex)
            {
                // Yeu cau 10: JSON sai cu phap -> bat loi va tu choi voi requeue=false
                Console.Error.WriteLine($"[LOI JSON] Khong the giai ma thong diep ({ex.Message}). Reject (requeue=false): {rawMessage}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            }
        };

        // Yeu cau 10: Tat auto-ack
        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker dang lang nghe hang doi '{QueueName}' tai {_rabbitHost}. Nhan Ctrl+C de dung...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Dung binh thuong khi Ctrl+C
        }
    }
}

sealed class MaterialSlipMessage
{
    public string SlipId { get; set; } = string.Empty;
    public string ItemCode { get; set; } = string.Empty;
    public int Quantity { get; set; }
}
