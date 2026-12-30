using System.Text.Json.Serialization;

namespace Server.Models;

/// <summary>
/// Thông điệp điều chuyển sách gửi qua RabbitMQ.
/// </summary>
public sealed class TransferMessage
{
    [JsonPropertyName("ticketId")]
    public string TicketId { get; set; } = string.Empty;

    [JsonPropertyName("bookId")]
    public string BookId { get; set; } = string.Empty;

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }
}
