using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "library.transfers";
var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost",
    UserName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "guest",
    Password = Environment.GetEnvironmentVariable("RABBITMQ_PASSWORD") ?? "guest"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(
    prefetchSize: 0,
    prefetchCount: 1,
    global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
        var transfer = JsonSerializer.Deserialize<TransferMessage>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? throw new JsonException("JSON không chứa phiếu.");

        if (string.IsNullOrWhiteSpace(transfer.TransferId) ||
            string.IsNullOrWhiteSpace(transfer.BookCode) ||
            transfer.CopyCount < 1)
        {
            throw new JsonException("Phiếu điều chuyển không hợp lệ.");
        }

        Console.WriteLine(
            $"Mã phiếu: {transfer.TransferId}; " +
            $"Mã đầu sách: {transfer.BookCode}; " +
            $"Số bản sách: {transfer.CopyCount}");

        await channel.BasicAckAsync(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"JSON sai cú pháp: {ex.Message}");
        await channel.BasicNackAsync(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false,
            requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine("Worker đang nhận phiếu tại library.transfers...");
await Task.Delay(Timeout.InfiniteTimeSpan);

sealed record TransferMessage(
    string TransferId,
    string BookCode,
    int CopyCount);
