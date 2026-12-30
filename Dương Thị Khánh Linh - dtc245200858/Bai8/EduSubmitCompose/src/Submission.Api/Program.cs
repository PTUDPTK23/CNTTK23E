using System.Collections.Concurrent;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true" ? "http://0.0.0.0:8080" : "http://localhost:5200");
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();
var app = builder.Build();
app.MapGet("/health", () => Results.Ok(new { status = "Healthy", student = StudentInfo.Mssv, machine = Environment.MachineName }));
app.MapGet("/", () => Results.Ok(new { service = "Submission.Api", student = StudentInfo.Mssv, queue = MessagingNames.GradingQueue }));
app.MapPost("/api/submissions", async (HttpRequest request, SubmissionStore store, RabbitMqPublisher publisher, CancellationToken ct) =>
{
    SubmitAssignmentRequest? input;
    try { input = await JsonSerializer.DeserializeAsync<SubmitAssignmentRequest>(request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web), ct); }
    catch (JsonException) { return Results.BadRequest(new { error = "JSON khong hop le" }); }
    if (input is null || string.IsNullOrWhiteSpace(input.StudentId) || string.IsNullOrWhiteSpace(input.AnswerText)) return Results.BadRequest(new { error = "studentId va answerText la bat buoc" });
    if (input.Priority is < 1 or > 3) return Results.BadRequest(new { error = "priority phai tu 1 den 3" });
    var id = store.Create();
    var statusUrl = $"/api/submissions/{id}";
    try { await publisher.PublishAsync(new GradingJobMessage(id, input.AssignmentId, input.StudentId, input.AnswerText, DateTimeOffset.UtcNow, input.Priority), ct); }
    catch { store.Remove(id); throw; }
    return Results.Accepted(statusUrl, new SubmissionAcceptedResponse(id, "Processing", statusUrl));
});
app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) => store.Get(submissionId) is { } status ? Results.Ok(new SubmissionStatusResponse(submissionId, status)) : Results.NotFound());
app.Run();
return 0;

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, string> _items = new();
    private int _last = 85800;
    public int Create() { var id = Interlocked.Increment(ref _last); _items[id] = "Processing"; return id; }
    public string? Get(int id) => _items.TryGetValue(id, out var status) ? status : null;
    public void Remove(int id) => _items.TryRemove(id, out _);
}

public sealed class RabbitMqPublisher : IAsyncDisposable
{
    private readonly IConnection _connection;
    public RabbitMqPublisher(IConfiguration config)
    {
        var factory = new ConnectionFactory { HostName = config["RabbitMq:HostName"] ?? "localhost", ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}" };
        _connection = factory.CreateConnectionAsync().GetAwaiter().GetResult();
        Console.WriteLine($"{StudentInfo.Tag} Connected to RabbitMQ");
    }
    public async Task PublishAsync(GradingJobMessage job, CancellationToken ct)
    {
        await using var channel = await _connection.CreateChannelAsync(cancellationToken: ct);
        await channel.QueueDeclareAsync(MessagingNames.GradingQueue, true, false, false, null, cancellationToken: ct);
        var body = JsonSerializer.SerializeToUtf8Bytes(job, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await channel.BasicPublishAsync("", MessagingNames.GradingQueue, false, new BasicProperties { ContentType = "application/json", MessageId = job.SubmissionId.ToString(), Persistent = true }, body, ct);
    }
    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
