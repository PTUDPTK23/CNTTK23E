namespace Worker.Models;

public sealed record TransferTicketMessage(
    string TicketId,
    string BookCode,
    int Copies);
