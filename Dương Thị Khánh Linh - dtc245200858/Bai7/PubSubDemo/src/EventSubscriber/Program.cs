using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var pattern = args.FirstOrDefault() ?? "#";
var factory = new ConnectionFactory { HostName = "localhost", ClientProvidedName = $"EventSubscriber-{StudentInfo.Mssv}-{pattern}" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(EventNames.Exchange, ExchangeType.Topic, true, false, null);
var queue = await channel.QueueDeclareAsync("", false, true, true, null);
await channel.QueueBindAsync(queue.QueueName, EventNames.Exchange, pattern, null);
Console.WriteLine($"{StudentInfo.Tag} Subscriber dang lang nghe: exchange={EventNames.Exchange}, pattern={pattern}");
Console.WriteLine($"{StudentInfo.Tag} Queue: {queue.QueueName}");
var processedIds = new ConcurrentDictionary<string, byte>();
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    DemoEvent? evt;
    try { evt = JsonSerializer.Deserialize<DemoEvent>(Encoding.UTF8.GetString(ea.Body.Span), new JsonSerializerOptions(JsonSerializerDefaults.Web)); }
    catch (JsonException) { await channel.BasicNackAsync(ea.DeliveryTag, false, false); return; }
    if (evt is null) { await channel.BasicNackAsync(ea.DeliveryTag, false, false); return; }
    if (!processedIds.TryAdd(evt.EventId, 0))
    {
        Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Bo qua trung lap: {evt.EventId}");
        await channel.BasicAckAsync(ea.DeliveryTag, false);
        return;
    }
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Nhan: {evt.EventId} [{ea.RoutingKey}] v{evt.Version} - {evt.Message}");
    await Task.Delay(500);
    await channel.BasicAckAsync(ea.DeliveryTag, false);
};
await channel.BasicConsumeAsync(queue.QueueName, false, consumer);
await Task.Delay(Timeout.InfiniteTimeSpan);

