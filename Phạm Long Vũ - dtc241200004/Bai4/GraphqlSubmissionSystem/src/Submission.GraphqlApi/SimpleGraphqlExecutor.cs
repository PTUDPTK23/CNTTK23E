public sealed class SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
{
    public GraphqlResponse Execute(string? query)
    {
        _ = assignments;
        return GraphqlResponse.FromError("Chua cai dat bo thuc thi.");
    }
}
