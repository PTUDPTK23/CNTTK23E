using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var assignments = new List<Assignment>
{
    new(1, "Bai tap REST API", "Xay dung API quan ly bai tap va luot nop.", new DateOnly(2026, 3, 15), true, 10,
        [new Submission("SV001", "received"), new Submission("SV002", "graded")]),
    new(2, "Bai tap SignalR", "Xay dung tong hop trang thai bai nop theo thoi gian thuc.", new DateOnly(2026, 3, 20), true, 10,
        [new Submission("SV001", "processing")]),
    new(3, "Bai tap GraphQL", "Xay dung diem cuoi GraphQL va may khach HttpClient.", new DateOnly(2026, 3, 25), false, 10, [])
};

var executor = new SimpleGraphqlExecutor(assignments);
app.MapGet("/", () => Results.Ok(new { service = "EduSubmit", graphqlEndpoint = "/graphql", restEndpoint = "/api/assignments" }));
app.MapGet("/api/assignments", () => Results.Ok(assignments));
app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors ? Results.BadRequest(response) : Results.Ok(response);
});
app.Run();

record Assignment(int Id, string Title, string Description, DateOnly DueDate, bool IsOpen, int MaxPoints, List<Submission> Submissions);
record Submission(string StudentCode, string Status);
record GraphqlRequest(string? Query);
sealed record GraphqlResponse(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, object?>? Data,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Errors)
{
    [JsonIgnore] public bool HasErrors => Errors is { Length: > 0 };
    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);
    public static GraphqlResponse FromError(string message) => new(null, [message]);
}
