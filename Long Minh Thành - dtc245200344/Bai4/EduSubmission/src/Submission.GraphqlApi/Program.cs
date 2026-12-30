var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var assignments = new List<Assignment>
{
    new(Id: 1, Title: "Bai tap REST API",
        Description: "Xay dung API quan ly bai tap va luot nop.",
        DueDate: new DateOnly(2026, 3, 15), IsOpen: true,
        Submissions: [ new Submission("SV001", "received"),
                       new Submission("SV002", "graded") ]),
    new(Id: 2, Title: "Bai tap SignalR",
        Description: "Cap nhat trang thai cham bai theo thoi gian thuc bang SignalR.",
        DueDate: new DateOnly(2026, 3, 22), IsOpen: true,
        Submissions: [ new Submission("SV001", "processing") ]),
    new(Id: 3, Title: "Bai tap GraphQL",
        Description: "Truy van linh hoat danh sach bai tap va luot nop bang GraphQL.",
        DueDate: new DateOnly(2026, 3, 29), IsOpen: false,
        Submissions: [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => "Submission.GraphqlApi is running.");

app.MapGet("/api/assignments", () => Results.Ok(assignments));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors ? Results.BadRequest(response)
                              : Results.Ok(response);
});

app.Run();

public record Assignment(int Id, string Title,
    string Description, DateOnly DueDate,
    bool IsOpen, List<Submission> Submissions);

public record Submission(string StudentCode, string Status);

public record GraphqlRequest(string? Query);
