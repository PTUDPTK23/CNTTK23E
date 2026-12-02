using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var books = new List<Book>
{
    new(1, "Clean Code", "Robert C. Martin", 2008, 42.50m),
    new(2, "The Pragmatic Programmer", "David Thomas and Andrew Hunt", 2019, 39.00m),
    new(3, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, 48.00m)
};

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphql",
    graphqlEndpoint = "/graphql",
    restEndpoint = "/api/books"
}));

app.MapGet("/api/books", () => Results.Ok(books));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var result = Execute(request.Query, books);
    return result.Errors is { Length: > 0 }
        ? Results.BadRequest(result)
        : Results.Ok(result);
});

app.Run();

static GraphqlResponse Execute(string? query, IReadOnlyList<Book> books)
{
    if (string.IsNullOrWhiteSpace(query))
        return GraphqlResponse.Error("Truy van GraphQL khong duoc rong.");

    var match = Regex.Match(query, @"\bbooks\s*\{(?<fields>[^{}]+)\}", RegexOptions.IgnoreCase);
    if (!match.Success)
        return GraphqlResponse.Error("Truy van can co dang: query { books { id title } }.");

    var fields = match.Groups["fields"].Value
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Distinct(StringComparer.Ordinal)
        .ToArray();
    if (fields.Length == 0)
        return GraphqlResponse.Error("Chon it nhat mot truong cua books.");

    var supported = new[] { "id", "title", "author", "publishedYear", "price" };
    var unknown = fields.Except(supported, StringComparer.Ordinal).ToArray();
    if (unknown.Length > 0)
        return GraphqlResponse.Error($"Truong khong ho tro: {string.Join(", ", unknown)}.");

    var data = books.Select(book =>
    {
        var row = new Dictionary<string, object?>();
        foreach (var field in fields)
        {
            row[field] = field switch
            {
                "id" => book.Id,
                "title" => book.Title,
                "author" => book.Author,
                "publishedYear" => book.PublishedYear,
                "price" => book.Price,
                _ => null
            };
        }
        return row;
    }).ToArray();

    return GraphqlResponse.Success(new Dictionary<string, object?> { ["books"] = data });
}

record Book(int Id, string Title, string Author, int PublishedYear, decimal Price);
record GraphqlRequest(string? Query);
record GraphqlResponse(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, object?>? Data,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Errors)
{
    public static GraphqlResponse Success(Dictionary<string, object?> data) => new(data, null);
    public static GraphqlResponse Error(string message) => new(null, [message]);
}
