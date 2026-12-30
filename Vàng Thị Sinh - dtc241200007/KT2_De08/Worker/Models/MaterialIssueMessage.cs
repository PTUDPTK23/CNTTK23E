namespace Worker.Models;

public sealed record MaterialIssueMessage(string VoucherId, string ItemCode, int Quantity);
