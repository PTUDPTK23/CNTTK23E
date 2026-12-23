using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;

var factory = new ConnectionFactory
{
    HostName = "localhost",
    ClientProvidedName = $"EventPublisher-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: EventNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

foreach (var key in RoutingKeys.All)
{
    var eventId =
        $"EVT-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";

    var evt = new DemoEvent(
        eventId,
        key,
        $"Su kien {key}",
        "1.0",
        DateTimeOffset.UtcNow);

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evt));

    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = eventId,
        Type = key,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: EventNames.Exchange,
        routingKey: key,
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine(
        $"{StudentInfo.Tag} Da phat {eventId} key={key}");
}

Console.WriteLine($"{StudentInfo.Tag} Da phat xong 5 su kien.");