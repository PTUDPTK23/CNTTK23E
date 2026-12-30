using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<MaterialsWorker>();
await builder.Build().RunAsync();

public sealed class MaterialsWorker : BackgroundService
{
    private const string QueueName = "workshop.materials";
    private readonly ILogger<MaterialsWorker> _logger;

    public MaterialsWorker(ILogger<MaterialsWorker> logger) => _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await channel.QueueDeclareAsync(
                    QueueName, durable: true, exclusive: false, autoDelete: false,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    try
                    {
                        var receipt = JsonSerializer.Deserialize<MaterialsReceipt>(delivery.Body.Span)
                            ?? throw new JsonException("Nội dung phiếu rỗng.");

                        Console.WriteLine(
                            $"Phiếu {receipt.ReceiptId}: mặt hàng {receipt.ItemCode}, số lượng {receipt.Quantity}");
                        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogError(ex, "JSON phiếu cấp vật tư không hợp lệ; loại bỏ thông điệp.");
                        await channel.BasicNackAsync(
                            delivery.DeliveryTag, multiple: false, requeue: false, stoppingToken);
                    }
                };

                await channel.BasicConsumeAsync(QueueName, autoAck: false, consumer, stoppingToken);
                _logger.LogInformation("Worker đang nghe hàng đợi {QueueName}.", QueueName);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Không kết nối được RabbitMQ; thử lại sau 2 giây.");
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }
}

public sealed record MaterialsReceipt(string ReceiptId, string ItemCode, int Quantity);
