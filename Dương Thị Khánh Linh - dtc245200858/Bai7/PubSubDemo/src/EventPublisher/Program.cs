using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;

var factory = new ConnectionFactory { HostName = "localhost", ClientProvidedName = $"EventPublisher-{StudentInfo.Mssv}" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(EventNames.Exchange, ExchangeType.Topic, true, false, null);
var mode = args.FirstOrDefault() ?? "default";
var count = args.Length > 1 && int.TryParse(args[1], out var parsed) ? parsed : 1;
Console.WriteLine($"{StudentInfo.Tag} Publisher connected; exchange={EventNames.Exchange}; mode={mode}");
if (mode.Equals("dup", StringComparison.OrdinalIgnoreCase))
{
    var id = NextId();
    await SendAsync("order.paid", new DemoEvent(id, "order.paid", "Thanh toan don hang (lan 1)", "1.0", DateTimeOffset.UtcNow));
    await SendAsync("order.paid", new DemoEvent(id, "order.paid", "Thanh toan don hang (lan 2 - TRUNG)", "1.0", DateTimeOffset.UtcNow));
}
else if (mode.Equals("v2", StringComparison.OrdinalIgnoreCase))
{
    var id = NextId();
    var v2 = new { EventId = id, EventType = "order.created", Message = "Don hang moi (phien ban 2.0, co Priority)", Version = "2.0", Timestamp = DateTimeOffset.UtcNow, Priority = "High" };
    await SendJsonAsync("order.created", id, "2.0", v2);
}
else if (mode.Equals("default", StringComparison.OrdinalIgnoreCase) || mode.Equals("all", StringComparison.OrdinalIgnoreCase))
{
    foreach (var key in EventNames.DefaultRoutingKeys)
        await SendAsync(key, new DemoEvent(NextId(), key, $"Su kien {key}", "1.0", DateTimeOffset.UtcNow));
}
else
{
    for (var i = 0; i < count; i++)
        await SendAsync(mode, new DemoEvent(NextId(), mode, $"Su kien {mode} #{i + 1}", "1.0", DateTimeOffset.UtcNow));
}
Console.WriteLine($"{StudentInfo.Tag} Xong. Publisher khong biet ai da nhan.");

string NextId() => $"EVT-{StudentInfo.Last4}-{Guid.NewGuid():N}"[..15];
async Task SendAsync(string key, DemoEvent evt) => await SendJsonAsync(key, evt.EventId, evt.Version, evt);
async Task SendJsonAsync<T>(string key, string eventId, string version, T evt)
{
    var body = JsonSerializer.SerializeToUtf8Bytes(evt, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    await channel.BasicPublishAsync(EventNames.Exchange, key, false, new BasicProperties { ContentType = "application/json", MessageId = eventId, Type = key, Persistent = true }, body);
    Console.WriteLine($"{StudentInfo.Tag} Da phat {eventId} key={key} v{version}");
}

