var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Query))
    {
        return Results.Json(
            new GraphqlResponse(null, ["Truy van khong duoc de trong."]),
            statusCode: StatusCodes.Status400BadRequest);
    }

    return Results.Json(new GraphqlResponse(
        new Dictionary<string, object?> { ["books"] = BookData.Books },
        null));
});

app.Run();
