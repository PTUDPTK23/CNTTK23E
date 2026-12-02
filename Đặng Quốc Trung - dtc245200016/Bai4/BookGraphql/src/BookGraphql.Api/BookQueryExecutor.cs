using System.Text.RegularExpressions;

internal static partial class BookQueryExecutor
{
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

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"\bbooks\s*\{\s*(?<fields>[^{}]*)\}")]
    private static partial Regex BooksSelectionRegex();
}
