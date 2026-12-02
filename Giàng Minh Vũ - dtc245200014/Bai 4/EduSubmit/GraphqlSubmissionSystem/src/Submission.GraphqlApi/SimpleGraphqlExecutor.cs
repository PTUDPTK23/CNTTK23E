using System.Text.RegularExpressions;

internal sealed class SimpleGraphqlExecutor(List<Assignment> assignments)
{
    private static readonly HashSet<string> SupportedAssignmentFields =
        ["id", "title", "description", "dueDate", "isOpen", "submissionCount"];

    public GraphqlResponse Execute(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return GraphqlResponse.Failure("Query khong duoc de trong.");

        var match = Regex.Match(query,
            @"^\s*(?:query(?:\s+[A-Za-z_][A-Za-z0-9_]*)?\s*)?\{\s*assignments\s*\{(?<fields>[^{}]*)\}\s*\}\s*$",
            RegexOptions.CultureInvariant);
        if (!match.Success)
            return GraphqlResponse.Failure("Query sai dinh dang. Hay dung { assignments { id title } }.");

        var fields = ParseAssignmentFields(match.Groups["fields"].Value);
        if (fields.Count == 0)
            return GraphqlResponse.Failure("Query phai yeu cau it nhat mot truong assignment.");

        var unsupported = fields.Except(SupportedAssignmentFields, StringComparer.Ordinal).ToArray();
        if (unsupported.Length > 0)
            return GraphqlResponse.Failure($"Truong khong ho tro: {string.Join(", ", unsupported)}.");

        return GraphqlResponse.Success(assignments.Select(a => ShapeAssignment(a, fields)).ToList());
    }

    public static List<string> ParseAssignmentFields(string query) =>
        Regex.Matches(query, @"[A-Za-z_][A-Za-z0-9_]*", RegexOptions.CultureInvariant)
            .Select(m => m.Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    private static Dictionary<string, object?> ShapeAssignment(Assignment assignment, IEnumerable<string> fields)
    {
        var shaped = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            switch (field)
            {
                case "id": shaped[field] = assignment.Id; break;
                case "title": shaped[field] = assignment.Title; break;
                case "description": shaped[field] = assignment.Description; break;
                case "dueDate": shaped[field] = assignment.DueDate.ToString("yyyy-MM-dd"); break;
                case "isOpen": shaped[field] = assignment.IsOpen; break;
                case "submissionCount": shaped[field] = assignment.Submissions.Count; break;
            }
        }
        return shaped;
    }
}

public sealed record GraphqlResponse(object? Data, string[]? Errors)
{
    public bool HasErrors => Errors is { Length: > 0 };
    public static GraphqlResponse Success(List<Dictionary<string, object?>> assignments) =>
        new(new Dictionary<string, object?> { ["assignments"] = assignments }, null);
    public static GraphqlResponse Failure(string error) => new(null, [error]);
}
