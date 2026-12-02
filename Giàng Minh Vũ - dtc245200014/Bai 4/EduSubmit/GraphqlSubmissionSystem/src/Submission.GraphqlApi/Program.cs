var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var assignments = new List<Assignment>
{
    new(1, "Bai tap REST API", "Xay dung API quan ly bai tap va luot nop.", new DateOnly(2026, 3, 15), true,
        [new("SV001", "received"), new("SV002", "graded")]),
    new(2, "Bai tap SignalR", "Xay dung ung dung cap nhat thoi gian thuc.", new DateOnly(2026, 4, 15), true,
        [new("SV001", "processing")]),
    new(3, "Bai tap GraphQL", "Xay dung API truy van GraphQL.", new DateOnly(2026, 5, 15), false, [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmit GraphQL API",
    graphqlEndpoint = "/graphql",
    restEndpoint = "/api/assignments"
}));

app.MapGet("/api/assignments", () => Results.Ok(assignments.Select(a => new AssignmentDto(
    a.Id, a.Title, a.Description, a.DueDate.ToString("yyyy-MM-dd"), a.IsOpen,
    a.Submissions.Select(s => new SubmissionDto(s.StudentCode, s.Status)).ToList())).ToList()));

app.MapPost("/graphql", (GraphqlRequest? request) =>
{
    var result = executor.Execute(request?.Query);
    return result.HasErrors ? Results.BadRequest(result) : Results.Ok(result);
});

app.Run();

record GraphqlRequest(string? Query);
record Assignment(int Id, string Title, string Description, DateOnly DueDate, bool IsOpen, List<Submission> Submissions);
record Submission(string StudentCode, string Status);
record AssignmentDto(int Id, string Title, string Description, string DueDate, bool IsOpen, List<SubmissionDto> Submissions);
record SubmissionDto(string StudentCode, string Status);
