namespace Server.Models;

public sealed record MaterialIssueMessage(string VoucherId, string ItemCode, int Quantity);
