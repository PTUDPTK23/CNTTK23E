using System.Text.Json.Serialization;

// Bước 3 (khung ban đầu trước khi cài đặt Execute & ShapeAssignment ở Bước 4-5)
sealed class SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
{
    public GraphqlResponse Execute(string? query)
    {
        _ = assignments;
        return GraphqlResponse.FromError("Chua cai dat SimpleGraphqlExecutor.");
    }
}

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
