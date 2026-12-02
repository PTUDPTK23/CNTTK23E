using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "Clean Code", "Robert C. Martin", 2008, "Programming"),
    new(4, "Eloquent JavaScript", "Marijn Haverbeke", 2018, "Web"),
    new(5, "Learning Web Design", "Jennifer Robbins", 2018, "Web")
};

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    return Results.Ok(ParseBookFields(request.Query));   // TẠM THỜI: xem đọc ra trường nào
});

app.Run();

static List<string> ParseBookFields(string query)
{
    var normalized = Regex.Replace(query, @"\s+", " ");
    var match = Regex.Match(normalized,
        @"books\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}",
        RegexOptions.IgnoreCase);

    if (!match.Success)
        return [];

    return match.Groups["fields"].Value
        .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Distinct(StringComparer.Ordinal)
        .ToList();
}

record Book(int Id, string Title, string Author, int Year, string Genre);
record GraphqlRequest(string Query);