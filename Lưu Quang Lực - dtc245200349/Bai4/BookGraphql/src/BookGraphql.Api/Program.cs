var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var items = BookData.Create();
app.MapGet("/", () => Results.Ok(new { service = "BookGraphqlApi", graphqlEndpoint = "/graphql" }));
app.MapPost("/graphql", (GraphqlRequest request) => Results.Ok(new { received = request.Query }));

app.Run();
public sealed record GraphqlRequest(string? Query);
