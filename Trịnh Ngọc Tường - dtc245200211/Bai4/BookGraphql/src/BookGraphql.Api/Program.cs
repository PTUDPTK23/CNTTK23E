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
    return Results.Ok(request);
});

app.Run();

// Bước 2 & 3: Record dữ liệu và thân yêu cầu GraphQL
record Book(int Id, string Title, string Author, int Year, string Genre);
record GraphqlRequest(string? Query);
