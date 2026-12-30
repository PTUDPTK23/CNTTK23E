using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "workshop.materials";

using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    stopping.Cancel();
};

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync(stopping.Token);
await using var channel = await connection.CreateChannelAsync(cancellationToken: stopping.Token);

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: false,
    exclusive: false,
    autoDelete: false,
    arguments: null,
    cancellationToken: stopping.Token);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    try
    {
        var ticket = JsonSerializer.Deserialize<MaterialTicket>(eventArgs.Body.Span);
        if (ticket is null
            || string.IsNullOrWhiteSpace(ticket.TicketId)
            || string.IsNullOrWhiteSpace(ticket.ItemCode)
            || ticket.Quantity < 1)
        {
            throw new JsonException("Phiếu vật tư thiếu dữ liệu hợp lệ.");
        }

        Console.WriteLine(
            $"Mã phiếu: {ticket.TicketId}, mã mặt hàng: {ticket.ItemCode}, số lượng: {ticket.Quantity}");
        await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"JSON không hợp lệ, từ chối phiếu: {ex.Message}");
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer,
    cancellationToken: stopping.Token);

Console.WriteLine($"Đang nhận phiếu từ hàng đợi {queueName}. Nhấn Ctrl+C để dừng.");
try
{
    await Task.Delay(Timeout.Infinite, stopping.Token);
}
catch (OperationCanceledException) when (stopping.IsCancellationRequested)
{
}

internal sealed record MaterialTicket(string TicketId, string ItemCode, int Quantity);
