namespace Server.Models;

public sealed record MaterialIssueMessage(
    string SlipId,
    string ItemCode,
    int Quantity);
