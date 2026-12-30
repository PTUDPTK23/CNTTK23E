using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
var factory = new ConnectionFactory { HostName = "localhost", Port = 5673 };
try
{
    await using var connection = await factory.CreateConnectionAsync();
    await using var channel = await connection.CreateChannelAsync();
    await channel.QueueDeclareAsync(queue: "workshop.materials", durable: true,
        exclusive: false, autoDelete: false, arguments: null);
    var consumer = new AsyncEventingBasicConsumer(channel);
    consumer.ReceivedAsync += async (_, ea) =>
    {
        MaterialTicket? ticket;
        try
        {
            ticket = JsonSerializer.Deserialize<MaterialTicket>(ea.Body.ToArray());
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"Invalid JSON: {ex.Message}");
            await channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false);
            return;
        }
        if (ticket is null || string.IsNullOrWhiteSpace(ticket.IssueId)
            || string.IsNullOrWhiteSpace(ticket.ItemCode) || ticket.Quantity < 1)
        {
            Console.WriteLine("Invalid ticket.");
            await channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false);
            return;
        }
        Console.WriteLine($"IssueId: {ticket.IssueId} | ItemCode: {ticket.ItemCode} | Quantity: {ticket.Quantity}");
        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    };
    await channel.BasicConsumeAsync(queue: "workshop.materials", autoAck: false, consumer: consumer);
    Console.WriteLine("Worker waiting on workshop.materials. Press Ctrl+C to stop.");
    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    try { await Task.Delay(Timeout.Infinite, stop.Token); }
    catch (OperationCanceledException) { }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Worker failed. Check RabbitMQ localhost: {ex.Message}");
    Environment.ExitCode = 1;
}
public sealed class MaterialTicket
{
    public string IssueId { get; set; } = "";
    public string ItemCode { get; set; } = "";
    public int Quantity { get; set; }
}
