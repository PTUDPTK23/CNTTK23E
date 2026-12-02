using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "Clean Code", "Robert C. Martin", 2008, "Software Engineering"),
    new(4, "The Pragmatic Programmer", "Andrew Hunt and David Thomas", 1999, "Programming"),
    new(5, "Refactoring", "Martin Fowler", 2018, "Software Engineering")
};

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.MapPost("/graphql", (GraphqlRequest? request) =>
{
    var result = ExecuteQuery(request?.Query, books);
    return result.Errors is null
        ? Results.Ok(new { data = new { books = result.Books } })
        : Results.Json(new { errors = result.Errors }, statusCode: StatusCodes.Status400BadRequest);
});

app.Run();

static List<string> ParseBookFields(string query)
{
    var match = Regex.Match(query, @"books\s*{\s*(?<fields>[A-Za-z\s]+?)\s*}");
    if (!match.Success)
    {
        return [];
    }

    return Regex.Split(match.Groups["fields"].Value.Trim(), @"\s+")
        .Where(field => !string.IsNullOrWhiteSpace(field))
        .Distinct(StringComparer.Ordinal)
        .ToList();
}

static QueryResult ExecuteQuery(string? query, List<Book> books)
{
    if (string.IsNullOrWhiteSpace(query))
    {
        return QueryResult.Failure("Query không được để trống.");
    }

    var match = Regex.Match(query, @"^\s*(?:\{\s*books\s*{\s*(?<fields>[A-Za-z\s]+?)\s*}\s*\}|books\s*{\s*(?<fields>[A-Za-z\s]+?)\s*})\s*$");
    if (!match.Success)
    {
        return QueryResult.Failure("Query sai định dạng. Hãy dùng books { id title ... }.");
    }

    var fields = ParseBookFields(query);
    if (fields.Count == 0)
    {
        return QueryResult.Failure("Query phải yêu cầu ít nhất một trường sách.");
    }

    var supportedFields = new HashSet<string>(["id", "title", "author", "year", "genre"], StringComparer.Ordinal);
    var unsupported = fields.Where(field => !supportedFields.Contains(field)).ToArray();
    if (unsupported.Length > 0)
    {
        return QueryResult.Failure($"Trường không được hỗ trợ: {string.Join(", ", unsupported)}.");
    }

    return QueryResult.Success(books.Select(book => ShapeBook(book, fields)).ToList());
}

static Dictionary<string, object?> ShapeBook(Book book, List<string> fields)
{
    var shaped = new Dictionary<string, object?>();
    foreach (var field in fields)
    {
        switch (field)
        {
            case "id": shaped[field] = book.Id; break;
            case "title": shaped[field] = book.Title; break;
            case "author": shaped[field] = book.Author; break;
            case "year": shaped[field] = book.Year; break;
            case "genre": shaped[field] = book.Genre; break;
        }
    }

    return shaped;
}

record GraphqlRequest(string? Query);
record QueryResult(List<Dictionary<string, object?>>? Books, string[]? Errors)
{
    public static QueryResult Success(List<Dictionary<string, object?>> books) => new(books, null);
    public static QueryResult Failure(string error) => new(null, [error]);
}

record Book(
    int Id,
    string Title,
    string Author,
    int Year,
    string Genre
);
