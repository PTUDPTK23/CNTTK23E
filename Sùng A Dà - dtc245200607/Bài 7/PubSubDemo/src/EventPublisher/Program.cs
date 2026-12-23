using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;
var factory = new ConnectionFactory { HostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost", ClientProvidedName = $"EventPublisher-{StudentInfo.Mssv}" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(EventNames.Exchange, ExchangeType.Topic, durable: true, autoDelete: false);
foreach (var key in RoutingKeys.All)
{
    var id = $"EVT-{StudentInfo.Last4}-{Guid.NewGuid():N}"[..15];
    var evt = new DemoEvent(id, key, $"Su kien {key}", "1.0", DateTimeOffset.UtcNow);
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evt));
    await channel.BasicPublishAsync(EventNames.Exchange, key, mandatory: false, basicProperties: new BasicProperties { ContentType = "application/json", MessageId = id, Type = key, Persistent = true }, body: body);
    Console.WriteLine($"{StudentInfo.Tag} Da phat {id} key={key} ({body.Length} byte)");
}
