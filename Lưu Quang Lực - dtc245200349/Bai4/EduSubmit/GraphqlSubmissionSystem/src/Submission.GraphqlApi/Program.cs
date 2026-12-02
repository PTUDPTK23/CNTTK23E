var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var items = AssignmentData.Create();
app.MapGet("/", () => Results.Ok(new { service = "EduSubmitGraphqlApi", graphqlEndpoint = "/graphql" }));
app.MapPost("/graphql", (GraphqlRequest request) => Results.Ok(new { received = request.Query }));
app.MapGet("/api/assignments", () => Results.Ok(items));

app.Run();
public sealed record GraphqlRequest(string? Query);
