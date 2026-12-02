namespace Submission.GraphqlApi;

public sealed record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    int MaxPoints,
    List<Submission> Submissions);

public sealed record Submission(string StudentCode, string Status);
