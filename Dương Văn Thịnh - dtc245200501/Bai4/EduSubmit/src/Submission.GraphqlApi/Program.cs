using System.Text.Json;
using Submission.GraphqlApi;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// The sample data stays in memory so the exercise can focus on GraphQL field selection.
var assignments = new List<Assignment>
{
    new(1, "Bai tap REST API", "Xay dung API quan ly bai tap va luot nop.", new DateOnly(2026, 3, 15), true,
        [new("SV001", "received"), new("SV002", "graded")]),
    new(2, "Bai tap SignalR", "Trao doi du lieu thoi gian thuc.", new DateOnly(2026, 3, 22), true,
        [new("SV001", "processing")]),
    new(3, "Bai tap GraphQL", "Truy van du lieu theo cac truong can thiet.", new DateOnly(2026, 3, 29), false, [])
};
var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new { service = "Submission GraphQL API", endpoint = "/graphql" }));
app.MapGet("/api/assignments", () => Results.Ok(assignments));
app.MapPost("/graphql", (GraphqlRequest? request) =>
{
    var response = executor.Execute(request?.Query);
    return response.Errors is { Count: > 0 }
        ? Results.Json(response, statusCode: StatusCodes.Status400BadRequest)
        : Results.Json(response);
});

app.Run();
