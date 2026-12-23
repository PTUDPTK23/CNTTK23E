// See https://aka.ms/new-console-template for more information
using EventContracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var bindingPattern = args.Length > 0 ? args[0] : "order.*";
var factory = new ConnectionFactory
{
    HostName = hostName,
    ClientProvidedName = $"EventSubscriber-{bindingPattern}-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(EventNames.Exchange, ExchangeType.Topic, durable: true,
    autoDelete: false, arguments: null);

var queueName = $"demo.subscriber.{bindingPattern.Replace("*", "star").Replace("#", "hash")}";
await channel.QueueDeclareAsync(queueName, durable: false, exclusive: true,
    autoDelete: true, arguments: null);
await channel.QueueBindAsync(queueName, EventNames.Exchange, bindingPattern, arguments: null);

Console.WriteLine($"{StudentInfo.Tag} Subscriber dang lang nghe: exchange={EventNames.Exchange}, pattern={bindingPattern}");
Console.WriteLine($"{StudentInfo.Tag} Queue: {queueName}");
Console.WriteLine($"{StudentInfo.Tag} (Buoc 5: chua nhan tin) Nhan Enter de thoat...");
Console.ReadLine();
