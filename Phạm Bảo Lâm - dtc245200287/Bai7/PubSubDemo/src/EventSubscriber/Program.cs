using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var bindingPattern = args.Length > 0 ? args[0] : "order.*";

var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName")
        ?? "localhost",
    UserName = Environment.GetEnvironmentVariable("RabbitMQ__UserName")
        ?? "guest",
    Password = Environment.GetEnvironmentVariable("RabbitMQ__Password")
        ?? "guest",
    ClientProvidedName =
        $"EventSubscriber-{bindingPattern}-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: EventNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null
);

var queueName = "demo.subscriber." +
    bindingPattern.Replace("*", "star").Replace("#", "hash");

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: false,
    exclusive: true,
    autoDelete: true,
    arguments: null
);

await channel.QueueBindAsync(
    queue: queueName,
    exchange: EventNames.Exchange,
    routingKey: bindingPattern,
    arguments: null
);

var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, eventArgs) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
        var evt = JsonSerializer.Deserialize<DemoEvent>(json);

        if (evt is null)
            throw new JsonException("Event rong");

        Console.WriteLine(
            $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] " +
            $"Nhan {evt.EventId} key={eventArgs.RoutingKey} " +
            $"version={evt.Version} message={evt.Message}"
        );

        await channel.BasicAckAsync(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false
        );
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{StudentInfo.Tag} Loi: {ex.Message}");

        await channel.BasicNackAsync(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false,
            requeue: false
        );
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer
);

Console.WriteLine(
    $"{StudentInfo.Tag} Subscriber dang nghe pattern={bindingPattern}"
);
Console.WriteLine($"{StudentInfo.Tag} Queue: {queueName}");
Console.WriteLine($"{StudentInfo.Tag} Nhan Enter de thoat...");

Console.ReadLine();