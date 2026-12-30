namespace Server.Models;

public sealed record BookTransferMessage(string TicketId, string BookId, int Quantity);
