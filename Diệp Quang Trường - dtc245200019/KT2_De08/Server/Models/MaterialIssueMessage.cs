namespace Server.Models;

/// <summary>
/// Thông điệp JSON gửi tới hàng đợi workshop.materials.
/// </summary>
public sealed record MaterialIssueMessage(
    string TicketId,
    string ItemCode,
    int Quantity);
