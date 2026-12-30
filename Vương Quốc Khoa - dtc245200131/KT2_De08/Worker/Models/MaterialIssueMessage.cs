namespace Worker.Models;

public sealed record MaterialIssueMessage(
    string SlipId,
    string ItemCode,
    int Quantity);
