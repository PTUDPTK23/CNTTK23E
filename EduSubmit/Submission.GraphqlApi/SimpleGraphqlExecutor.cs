using System.Text.RegularExpressions;

sealed class SimpleGraphqlExecutor
{
    private readonly IReadOnlyList<Assignment> _assignments;
    private static readonly string[] SupportedFields = ["id", "title", "description", "dueDate", "isOpen", "submissionCount", "maxPoints"];

    public SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments) => _assignments = assignments;

    public GraphqlResponse Execute(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");

        var match = Regex.Match(query, @"\bassignments\s*\{(?<fields>[^{}]+)\}", RegexOptions.IgnoreCase);
        if (!match.Success)
            return GraphqlResponse.FromError("Truy van can co dang: query { assignments { id title } }.");

        var fields = match.Groups["fields"].Value
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();
        if (fields.Length == 0)
            return GraphqlResponse.FromError("Chon it nhat mot truong cua assignments.");
        var unsupported = fields.Except(SupportedFields, StringComparer.Ordinal).ToArray();
        if (unsupported.Length > 0)
            return GraphqlResponse.FromError($"Truong khong ho tro: {string.Join(", ", unsupported)}.");

        var rows = _assignments.Select(assignment =>
        {
            var row = new Dictionary<string, object?>();
            foreach (var field in fields)
                row[field] = field switch
                {
                    "id" => assignment.Id,
                    "title" => assignment.Title,
                    "description" => assignment.Description,
                    "dueDate" => assignment.DueDate.ToString("yyyy-MM-dd"),
                    "isOpen" => assignment.IsOpen,
                    "submissionCount" => assignment.Submissions.Count,
                    "maxPoints" => assignment.MaxPoints,
                    _ => null
                };
            return row;
        }).ToArray();

        return GraphqlResponse.FromData(new Dictionary<string, object?> { ["assignments"] = rows });
    }
}
