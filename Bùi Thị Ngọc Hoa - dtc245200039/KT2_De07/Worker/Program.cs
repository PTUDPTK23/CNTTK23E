using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "library.transfers";

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (model, ea) =>
{
    var body = ea.Body.ToArray();
    var json = Encoding.UTF8.GetString(body);

    try
    {
        var transfer = JsonSerializer.Deserialize<TransferMessage>(json);

        if (transfer == null || string.IsNullOrWhiteSpace(transfer.TicketId))
        {
            throw new JsonException("Dữ liệu phiếu không hợp lệ.");
        }

        Console.WriteLine(
            $"[XU LY] Ma phieu: {transfer.TicketId} | Ma dau sach: {transfer.BookId} | So ban: {transfer.Copies}");

        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[LOI] Khong the giai ma JSON: {ex.Message} | Raw: {json}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker dang lang nghe tren hang doi '{QueueName}'. Nhan Enter de thoat...");
Console.ReadLine();

record TransferMessage(string TicketId, string BookId, int Copies);