public record TransferTicket(string TicketId, string BookCode, int Copies)
{
    public const string Queue = "library.transfers";
    public static RabbitMQ.Client.ConnectionFactory Factory() => new()
    {
        HostName = "localhost",
        Port = int.Parse(Environment.GetEnvironmentVariable("LIBRARY_PORT") ?? "5672")
    };
}
