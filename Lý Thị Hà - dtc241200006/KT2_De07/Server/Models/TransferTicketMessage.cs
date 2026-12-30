namespace Server.Models;

public sealed record TransferTicketMessage(
    string TicketId,
    string BookCode,
    int Copies);
