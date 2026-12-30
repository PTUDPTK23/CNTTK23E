using System.Text.Json.Serialization;

namespace Worker.Models;

/// <summary>
/// Thông điệp điều chuyển sách nhận từ hàng đợi RabbitMQ.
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
