using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5000");
builder.Services.AddSignalR();
builder.Services.AddSingleton<CourseStore>();

var app = builder.Build();

app.MapGet("/api/courses", (CourseStore store) => Results.Ok(store.GetAll()));

app.MapGet("/api/courses/{id:int}", (int id, CourseStore store) =>
{
    var course = store.Get(id);
    return course is null ? Results.NotFound() : Results.Ok(course);
});

app.MapPost("/api/courses", async (CreateCourseRequest? request, CourseStore store,
    IHubContext<CourseHub> hub) =>
{
    if (string.IsNullOrWhiteSpace(request?.Name))
        return Results.BadRequest(new { error = "Name is required and cannot be blank." });

    var course = store.Create(request.Name.Trim());
    await hub.Clients.All.SendAsync("CourseCreated", course);
    return Results.Created($"/api/courses/{course.Id}", course);
});

app.MapPut("/api/courses/{id:int}", async (int id, UpdateCourseRequest? request,
    CourseStore store, IHubContext<CourseHub> hub) =>
{
    if (request is null)
        return Results.BadRequest(new { error = "A JSON body with isCompleted is required." });

    var course = store.UpdateCompletion(id, request.IsCompleted);
    if (course is null)
        return Results.NotFound();

    await hub.Clients.All.SendAsync("CourseUpdated", course);
    return Results.Ok(course);
});

app.MapHub<CourseHub>("/hubs/courses");
app.Run();

public sealed record CreateCourseRequest(string? Name);
public sealed record UpdateCourseRequest(bool IsCompleted);
public sealed record CourseItem(int Id, string Name, bool IsCompleted);

public sealed class CourseHub : Hub;

public sealed class CourseStore
{
    private readonly ConcurrentDictionary<int, CourseItem> _courses = new();
    private int _nextId;

    public IReadOnlyList<CourseItem> GetAll() => _courses.Values.OrderBy(course => course.Id).ToArray();

    public CourseItem? Get(int id) => _courses.GetValueOrDefault(id);

    public CourseItem Create(string name)
    {
        var course = new CourseItem(Interlocked.Increment(ref _nextId), name, false);
        _courses[course.Id] = course;
        return course;
    }

    public CourseItem? UpdateCompletion(int id, bool isCompleted)
    {
        while (_courses.TryGetValue(id, out var current))
        {
            var updated = current with { IsCompleted = isCompleted };
            if (_courses.TryUpdate(id, updated, current))
                return updated;
        }

        return null;
    }
}
