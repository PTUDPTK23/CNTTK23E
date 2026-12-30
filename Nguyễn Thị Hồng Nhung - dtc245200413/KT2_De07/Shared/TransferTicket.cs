namespace LibraryTransfers;

public class TransferTicket
{
    public const string QueueName = "library.transfers";

    public string TicketId { get; set; } = "";

    public string BookId { get; set; } = "";

    public int Quantity { get; set; }
}