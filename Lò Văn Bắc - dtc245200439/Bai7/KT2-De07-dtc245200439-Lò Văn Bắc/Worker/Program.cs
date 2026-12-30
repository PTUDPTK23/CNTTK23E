using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;

const string queueName = "library.transfers";

var factory = new ConnectionFactory
{
    HostName = "localhost"
};

IConnection? connection = null;
IChannel? channel = null;

for (var attempt = 1; attempt <= 30; attempt++)
{
    try
    {
        connection = await factory.CreateConnectionAsync();
        channel = await connection.CreateChannelAsync();
        break;
    }
    catch (Exception ex)
    {
        if (attempt == 30)
        {
            Console.WriteLine($"Không thể kết nối RabbitMQ: {ex.Message}");
            return;
        }

        await Task.Delay(1000);
    }
}

if (connection is null || channel is null)
{
    return;
}

await channel.QueueDeclareAsync(
    queueName,
    durable: true,
    exclusive: false,
    autoDelete: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(delivery.Body.Span);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (!TryGetString(root, "ticketCode", "ticket_code", "TicketCode", "Ticket_code", out var ticketCode) ||
            !TryGetString(root, "bookCode", "book_code", "BookCode", "Book_code", out var bookCode) ||
            !TryGetInt(root, "copyCount", "copy_count", "CopyCount", "Copy_count", out var copyCount) ||
            string.IsNullOrWhiteSpace(ticketCode) ||
            string.IsNullOrWhiteSpace(bookCode) ||
            copyCount < 1)
        {
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: false);
            return;
        }

        Console.WriteLine(
            $"Phiếu {ticketCode}: mã đầu sách {bookCode}, số bản sách {copyCount}");

        await channel.BasicAckAsync(
            delivery.DeliveryTag,
            multiple: false);
    }
    catch (JsonException)
    {
        await channel.BasicNackAsync(
            delivery.DeliveryTag,
            multiple: false,
            requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queueName,
    autoAck: false,
    consumer);

Console.WriteLine("Worker đang nhận phiếu từ library.transfers...");
await Task.Delay(Timeout.InfiniteTimeSpan);

static bool TryGetString(
    JsonElement root,
    string name1,
    string name2,
    string name3,
    string name4,
    out string? value)
{
    foreach (var name in new[] { name1, name2, name3, name4 })
    {
        if (root.TryGetProperty(name, out var element) &&
            element.ValueKind == JsonValueKind.String)
        {
            value = element.GetString();
            return true;
        }
    }

    value = null;
    return false;
}

static bool TryGetInt(
    JsonElement root,
    string name1,
    string name2,
    string name3,
    string name4,
    out int value)
{
    foreach (var name in new[] { name1, name2, name3, name4 })
    {
        if (root.TryGetProperty(name, out var element))
        {
            if (element.ValueKind == JsonValueKind.Number &&
                element.TryGetInt32(out value))
            {
                return true;
            }
        }
    }

    value = 0;
    return false;
}
