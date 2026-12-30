using System.Text.Json.Serialization;

namespace Library.Transfers;

internal sealed record TransferTicket(
    [property: JsonPropertyName("ticketCode"), JsonRequired] string TicketCode,
    [property: JsonPropertyName("bookCode"), JsonRequired] string BookCode,
    [property: JsonPropertyName("copyCount"), JsonRequired] int CopyCount)
{
    public const string QueueName = "library.transfers";
}
