using RabbitMQ.Client;

public record MaterialTicket(string TicketId, string ItemCode, int Quantity)
{
    public const string QueueName = "workshop.materials";

    public static ConnectionFactory CreateFactory() => new()
    {
        HostName = "localhost",
        Port = int.Parse(Environment.GetEnvironmentVariable("RABBITMQ_PORT") ?? "5672")
    };
}
