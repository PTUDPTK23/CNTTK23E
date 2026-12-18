using System.Text;
using RabbitMQ.Client;

var host = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var message = args.Length == 0 ? "Task created at " + DateTimeOffset.UtcNow : string.Join(' ', args);
var factory = new ConnectionFactory { HostName = host };

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync("edusubmit.tasks", durable: true, exclusive: false, autoDelete: false);

var body = Encoding.UTF8.GetBytes(message);
var properties = new BasicProperties { ContentType = "text/plain", Persistent = true };
await channel.BasicPublishAsync(string.Empty, "edusubmit.tasks", true, properties, body);
Console.WriteLine($"Published to edusubmit.tasks: {message}");
