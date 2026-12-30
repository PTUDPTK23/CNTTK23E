using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;
var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Services.AddHostedService<TransferWorker>();
using var host = builder.Build();
await host.RunAsync();

public sealed class TransferWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        // Tự khai báo hàng đợi để Worker có thể khởi động trước Server.
        await channel.QueueDeclareAsync(queue: "library.transfers", durable: true,
            exclusive: false, autoDelete: false, arguments: null, cancellationToken: stoppingToken);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, message) =>
        {
            try
            {
                var transfer = JsonSerializer.Deserialize<TransferMessage>(message.Body.Span);
                if (transfer is null || string.IsNullOrWhiteSpace(transfer.TransferId)
                    || string.IsNullOrWhiteSpace(transfer.BookId) || transfer.Quantity < 1)
                {
                    Console.WriteLine("Bỏ qua phiếu thiếu dữ liệu hợp lệ.");
                    return Task.CompletedTask;
                }
                Console.WriteLine($"Phiếu {transfer.TransferId} | Đầu sách: {transfer.BookId} | Số bản: {transfer.Quantity}");
            }
            catch (JsonException exception)
            {
                Console.WriteLine($"Không đọc được JSON: {exception.Message}");
            }
            return Task.CompletedTask;
        };
        // Bài làm đến câu 9: dùng auto-ack, chưa thực hiện câu 10.
        await channel.BasicConsumeAsync(queue: "library.transfers", autoAck: true,
            consumer: consumer, cancellationToken: stoppingToken);
        Console.WriteLine("Đang chờ phiếu tại library.transfers. Nhấn Ctrl+C để dừng.");
        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
public sealed record TransferMessage(string TransferId, string BookId, int Quantity);
