using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Bước 2: Dữ liệu mẫu 5 cuốn sách trong bộ nhớ (thay cho CSDL)
var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "Clean Architecture", "Robert C. Martin", 2017, "Architecture"),
    new(4, "Distributed Systems", "Maarten van Steen", 2023, "Distributed"),
    new(5, "ASP.NET Core in Action", "Andrew Lock", 2023, "Web")
};

// Bước 3: Endpoint giới thiệu dịch vụ
app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

// Bước 3: Một điểm cuối duy nhất POST /graphql nhận mọi truy vấn
app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var fields = string.IsNullOrWhiteSpace(request.Query)
        ? []
        : ParseBookFields(request.Query);

    return Results.Ok(new { query = request.Query, parsedFields = fields });
});

app.Run();

// Bước 4: Đọc danh sách tên trường từ truy vấn dạng "books { ... }"
static List<string> ParseBookFields(string query)
{
    var normalized = Regex.Replace(query, @"\s+", " ");
    var match = Regex.Match(
        normalized,
        @"books\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}",
        RegexOptions.IgnoreCase);

    if (!match.Success)
        return [];

    return match.Groups["fields"].Value
        .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Distinct(StringComparer.Ordinal)
        .ToList();
}

// Bước 2 & 3: Record dữ liệu và thân yêu cầu GraphQL
record Book(int Id, string Title, string Author, int Year, string Genre);
record GraphqlRequest(string? Query);
