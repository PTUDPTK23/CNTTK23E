using System.Text.Json.Serialization;

sealed class SimpleGraphqlExecutor(List<Assignment> assignments)
{
    public GraphqlResponse Execute(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");

        return GraphqlResponse.FromData(new() { ["count"] = assignments.Count });
    }
}

record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    List<Submission> Submissions,
    int MaxPoints);

record Submission(string StudentCode, string Status);
record GraphqlRequest(string? Query);

sealed record GraphqlResponse(
    Dictionary<string, object?>? Data,
    string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data)
        => new(data, null);

    public static GraphqlResponse FromError(string message)
        => new(null, [message]);
}
