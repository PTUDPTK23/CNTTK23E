using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

public record GraphqlError(string Message);

public record GraphqlResponse(object? Data, List<GraphqlError>? Errors = null)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Count: > 0 };

    public static GraphqlResponse FromError(string message) =>
        new(Data: null, Errors: [new GraphqlError(message)]);

    public static GraphqlResponse FromData(object data) =>
        new(Data: data, Errors: null);
}

public sealed partial class SimpleGraphqlExecutor
{
    private static readonly string[] SupportedAssignmentFields =
    [
        "id", "title", "description", "dueDate",
        "isOpen", "submissionCount"
    ];

    private readonly List<Assignment> _assignments;

    public SimpleGraphqlExecutor(List<Assignment> assignments)
    {
        _assignments = assignments;
    }

    public GraphqlResponse Execute(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");

        var requestedFields = ParseAssignmentFields(query);
        if (requestedFields.Count == 0)
            return GraphqlResponse.FromError(
                "Truy van can co dang: query { assignments { id title } }.");

        var unsupportedFields = requestedFields
            .Except(SupportedAssignmentFields, StringComparer.Ordinal)
            .ToArray();
        if (unsupportedFields.Length > 0)
            return GraphqlResponse.FromError(
                $"Truong khong ho tro: {string.Join(", ", unsupportedFields)}.");

        var projectedAssignments = _assignments
            .Select(assignment => ShapeAssignment(assignment, requestedFields))
            .ToList();

        return GraphqlResponse.FromData(new Dictionary<string, object?>
        {
            ["assignments"] = projectedAssignments
        });
    }

    private static List<string> ParseAssignmentFields(string query)
    {
        var match = AssignmentsQueryRegex().Match(query);
        if (!match.Success)
            return [];

        return match.Groups[1].Value
            .Split([' ', '\t', '\r', '\n', ','],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static Dictionary<string, object?> ShapeAssignment(
        Assignment assignment,
        IReadOnlyList<string> requestedFields)
    {
        var shaped = new Dictionary<string, object?>(requestedFields.Count, StringComparer.Ordinal);
        foreach (var field in requestedFields)
        {
            shaped[field] = field switch
            {
                "id"              => assignment.Id,
                "title"           => assignment.Title,
                "description"     => assignment.Description,
                "dueDate"         => assignment.DueDate.ToString("yyyy-MM-dd"),
                "isOpen"          => assignment.IsOpen,
                "submissionCount" => assignment.Submissions.Count,
                _                 => null
            };
        }

        return shaped;
    }

    [GeneratedRegex(@"^\s*(?:query(?:\s+\w+)?\s+)?\{\s*assignments\s*\{\s*([^}]*)\}\s*\}\s*$",
        RegexOptions.Singleline)]
    private static partial Regex AssignmentsQueryRegex();
}
