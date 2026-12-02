using System.Text.RegularExpressions;

internal static partial class BookQueryExecutor
{
    private static readonly HashSet<string> SupportedFields =
    [
        "id", "title", "author", "year", "genre"
    ];

    internal static GraphqlExecutionResult ExecuteQuery(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Error("Truy van khong duoc de trong.");
        }

        var requestedFields = ParseBookFields(query);
        if (requestedFields is null)
        {
            return Error("Truy van khong dung dang books { ... }.");
        }

        var unsupportedField = requestedFields.FirstOrDefault(field => !SupportedFields.Contains(field));
        if (unsupportedField is not null)
        {
            return Error($"Truong khong ho tro: {unsupportedField}");
        }

        var data = new Dictionary<string, object?>
        {
            ["books"] = BookData.Books
        };

        return new GraphqlExecutionResult(
            StatusCodes.Status200OK,
            new GraphqlResponse(data, null));
    }

    internal static IReadOnlyList<string>? ParseBookFields(string query)
    {
        var normalizedQuery = WhitespaceRegex().Replace(query, " ").Trim();
        var match = BooksSelectionRegex().Match(normalizedQuery);

        if (!match.Success)
        {
            return null;
        }

        var fields = match.Groups["fields"].Value
            .Split([' ', '\t', '\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return fields.Length == 0 ? null : fields;
    }

    private static GraphqlExecutionResult Error(string message) =>
        new(
            StatusCodes.Status400BadRequest,
            new GraphqlResponse(null, [message]));

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"\bbooks\s*\{\s*(?<fields>[^{}]*)\}")]
    private static partial Regex BooksSelectionRegex();
}

internal sealed record GraphqlExecutionResult(int StatusCode, GraphqlResponse Response);
