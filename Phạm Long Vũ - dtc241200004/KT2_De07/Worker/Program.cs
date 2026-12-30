using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "library.transfers";
var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("BookTransfer.Worker");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.Span);
    var msg = JsonSerializer.Deserialize<TransferJobMessage>(json);

    if (msg is not null)
    {
        Console.WriteLine($"[DIEU CHUYEN] Ma phieu: {msg.ma_phieu} | Ma dau sach: {msg.sach} | So ban: {msg.so_ban}");
    }

    return Task.CompletedTask;
};

await channel.BasicConsumeAsync(queue: queueName, autoAck: true, consumer: consumer);

Console.WriteLine($"Worker dang lang nghe hang doi '{queueName}' tai '{hostName}'. Nhan Ctrl+C de dung.");

using var stopCts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stopCts.Cancel(); };
try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, stopCts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Worker da dung.");
}

sealed record TransferJobMessage(string ma_phieu, string sach, int so_ban);
