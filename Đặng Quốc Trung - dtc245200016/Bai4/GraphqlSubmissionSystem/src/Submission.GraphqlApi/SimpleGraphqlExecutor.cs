internal sealed class SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
{
    internal GraphqlExecutionResult Execute(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return new GraphqlExecutionResult(
                StatusCodes.Status400BadRequest,
                new GraphqlResponse(null, ["Truy van khong duoc de trong."]));
        }

        var data = new Dictionary<string, object?>
        {
            ["assignments"] = assignments
        };

        return new GraphqlExecutionResult(
            StatusCodes.Status200OK,
            new GraphqlResponse(data, null));
    }
}
