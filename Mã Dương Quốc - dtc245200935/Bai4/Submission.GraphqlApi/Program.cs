using System.Text.RegularExpressions;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var books = new List<Book>
{
    new(1, "Lap trinh C#", "Nguyen Van A", 2024, "Programming"),
    new(2, "ASP.NET Core", "Tran Thi B", 2025, "Web"),
    new(3, "GraphQL co ban", "Le Van C", 2026, "Programming")
};

app.MapGet("/graphql", () => Results.Ok(new { status = "ok" }));
app.MapPost("/graphql", (GraphQLRequest request) =>
{
    var response = GraphQLExecutor.ExecuteQuery(request.Query, books);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

public sealed record Book(int Id, string Title, string Author, int Year, string Genre);

public sealed record GraphQLRequest(string Query);

public sealed class GraphQLResponse
{
    public object? Data { get; init; }
    public List<GraphQLError>? Errors { get; init; }

    [JsonIgnore]
    public bool HasErrors => Errors is { Count: > 0 };

    public static GraphQLResponse FromError(string message)
    {
        return new GraphQLResponse
        {
            Data = null,
            Errors = [new GraphQLError(message)]
        };
    }

    public static GraphQLResponse FromData(object data)
    {
        return new GraphQLResponse
        {
            Data = data,
            Errors = null
        };
    }
}

public sealed record GraphQLError(string Message);

public static class GraphQLExecutor
{
    public static GraphQLResponse ExecuteQuery(string? query, List<Book> books)
    {
        if (string.IsNullOrWhiteSpace(query))
            return GraphQLResponse.FromError("Truy van GraphQL khong duoc rong.");

        var requestedFields = GraphQLFieldParser.ParseBookFields(query);
        if (requestedFields.Count == 0)
            return GraphQLResponse.FromError("Truy van can co dang: { ... }.");

        var supportedFields = new HashSet<string>(
            ["id", "title", "author", "year", "genre"],
            StringComparer.OrdinalIgnoreCase);

        var unsupported = requestedFields
            .Where(field => !supportedFields.Contains(field))
            .ToList();

        if (unsupported.Count > 0)
            return GraphQLResponse.FromError($"Truong khong ho tro: {string.Join(", ", unsupported)}.");

        var shaped = books.Select(book => GraphQLShaper.ShapeBook(book, requestedFields)).ToList();
        return GraphQLResponse.FromData(new { books = shaped });
    }
}

public static class GraphQLShaper
{
    public static Dictionary<string, object?> ShapeBook(Book book, List<string> fields)
    {
        var shaped = new Dictionary<string, object?>();

        foreach (var field in fields)
        {
            var normalizedField = field.Trim().ToLowerInvariant();
            shaped[field] = normalizedField switch
            {
                "id" => book.Id,
                "title" => book.Title,
                "author" => book.Author,
                "year" => book.Year,
                "genre" => book.Genre,
                _ => null
            };
        }

        return shaped;
    }
}

public static class GraphQLFieldParser
{
    public static List<string> ParseBookFields(string query)
    {
        var normalized = Regex.Replace(query, @"\s+", " ");
        var match = Regex.Match(
            normalized,
            @"\bbooks\s*\{(?<fields>[A-Za-z0-9\s|,]*)\}",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return [];

        return match.Groups["fields"].Value
            .Split([' ', ',', '|'], StringSplitOptions.RemoveEmptyEntries)
            .Select(field => field.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}
