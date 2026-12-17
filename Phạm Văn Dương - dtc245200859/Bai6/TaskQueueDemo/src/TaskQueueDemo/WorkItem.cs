public sealed record WorkItem(
    Guid Id,
    string Name,
    int DurationMs,
    DateTimeOffset CreatedAt);
