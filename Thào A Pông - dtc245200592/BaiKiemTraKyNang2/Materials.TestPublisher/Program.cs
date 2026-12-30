using System.Text;
using RabbitMQ.Client;

const string queueName = "workshop.materials";

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "printuser",
    Password = "printpass123"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: false,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var body = Encoding.UTF8.GetBytes("{ JSON SAI");

await channel.BasicPublishAsync(
    exchange: "",
    routingKey: queueName,
    body: body);

Console.WriteLine("Da gui JSON loi vao RabbitMQ.");