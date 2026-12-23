using EventContracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = hostName,
    UserName = Environment.GetEnvironmentVariable("RabbitMQ__UserName")
        ?? "guest",
    Password = Environment.GetEnvironmentVariable("RabbitMQ__Password")
        ?? "guest",
    ClientProvidedName = $"EventPublisher-{StudentInfo.Mssv}"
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

Console.WriteLine($"{StudentInfo.Tag} Da khai bao exchange {EventNames.Exchange} (topic).");
Console.WriteLine($"{StudentInfo.Tag} Nhan Enter de thoat...");
Console.ReadLine();