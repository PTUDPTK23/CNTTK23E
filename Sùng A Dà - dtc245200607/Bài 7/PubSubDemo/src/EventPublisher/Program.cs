using EventContracts;
using RabbitMQ.Client;
var factory = new ConnectionFactory { HostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(EventNames.Exchange, ExchangeType.Topic, durable: true, autoDelete: false);
Console.WriteLine($"{StudentInfo.Tag} Da khai bao exchange {EventNames.Exchange} (topic). Nhan Enter de thoat...");
Console.ReadLine();
