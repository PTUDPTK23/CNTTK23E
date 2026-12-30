namespace Worker.Models;

/// <summary>
/// Thông điệp JSON nhận từ hàng đợi workshop.materials.
/// </summary>
public sealed record MaterialIssueMessage(
    string TicketId,
    string ItemCode,
    int Quantity);
