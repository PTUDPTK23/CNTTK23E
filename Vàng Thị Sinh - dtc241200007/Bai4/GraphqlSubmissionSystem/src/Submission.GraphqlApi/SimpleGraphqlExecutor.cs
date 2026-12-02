namespace Submission.GraphqlApi;

sealed class SimpleGraphqlExecutor
{
    private readonly List<Assignment> _assignments;

    public SimpleGraphqlExecutor(List<Assignment> assignments)
    {
        _assignments = assignments;
    }

    public GraphqlResponse Execute(string? query)
    {
        // Tạm ở Bước 2-3: sẽ hoàn thiện 3 nấc kiểm tra và ShapeAssignment ở Bước 4-5
        return GraphqlResponse.FromError("Chua cai dat bo thuc thi Execute.");
    }
}

sealed record GraphqlResponse(Dictionary<string, object?>? Data, string[]? Errors)
{
    public bool HasErrors => Errors is { Length: > 0 };
    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);
    public static GraphqlResponse FromError(string message) => new(null, [message]);
}

record Submission(string StudentCode, string Status);

record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    List<Submission> Submissions);