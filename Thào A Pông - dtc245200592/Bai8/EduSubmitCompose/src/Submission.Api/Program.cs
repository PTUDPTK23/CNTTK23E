using System.Collections.Concurrent;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

if (args.Contains("--health"))
{
    var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080";
    try
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var r = await probe.GetAsync($"http://localhost:{port}/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();

var app = builder.Build();
var logger = app.Logger;
var rabbitHost = builder.Configuration["RabbitMq:HostName"] ?? "localhost";
var submissions = new ConcurrentDictionary<int, SubmissionRecord>();
int nextSeq = 0;

app.MapHealthChecks("/health");

app.MapGet("/", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    service = "Submission.Api",
    machine = Environment.MachineName,
    rabbitHost
}));

app.MapPost("/api/submissions", async (CreateSubmissionRequest req) =>
{
    var seq = Interlocked.Increment(ref nextSeq);
    var id = StudentInfo.MakeSubmissionId(seq);
    var studentId = string.IsNullOrWhiteSpace(req.StudentId) ? StudentInfo.Mssv : req.StudentId.Trim();
    var assignmentId = string.IsNullOrWhiteSpace(req.AssignmentId) ? "Bai8" : req.AssignmentId.Trim();
    var now = DateTimeOffset.UtcNow;

    var record = new SubmissionRecord(id, studentId, assignmentId, "Processing", now);
    submissions[id] = record;

    // Co y mo ket noi den RabbitMQ de gui job; neu RabbitMQ dung (PT3) -> 500 nhung /health van 200
    var factory = new ConnectionFactory
    {
        HostName = rabbitHost,
        ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
    };

    await using var connection = await factory.CreateConnectionAsync();
    await using var channel = await connection.CreateChannelAsync();
    await channel.QueueDeclareAsync(
        queue: RabbitMqNames.GradingJobsQueue,
        durable: true,
        exclusive: false,
        autoDelete: false);

    var job = new SubmissionJob(id, studentId, assignmentId, req.Code ?? "Console.WriteLine(\"OK\");", now);
    var body = JsonSerializer.SerializeToUtf8Bytes(job);
    var props = new BasicProperties
    {
        Persistent = true,
        ContentType = "application/json"
    };

    await channel.BasicPublishAsync(
        exchange: "",
        routingKey: RabbitMqNames.GradingJobsQueue,
        mandatory: false,
        basicProperties: props,
        body: body);

    logger.LogInformation("{Tag} Da nhan submission {SubmissionId} (student={StudentId}) -> da dua vao queue {Queue}",
        StudentInfo.Tag, id, studentId, RabbitMqNames.GradingJobsQueue);

    return Results.Accepted($"/api/submissions/{id}", new
    {
        submissionId = id,
        studentId,
        assignmentId,
        status = "Processing",
        submittedAt = now
    });
});

app.MapGet("/api/submissions/{id:int}", (int id) =>
{
    return submissions.TryGetValue(id, out var record)
        ? Results.Ok(record)
        : Results.NotFound(new { error = $"Khong tim thay submission {id}" });
});

app.Run();
return 0;

public sealed record CreateSubmissionRequest(
    string? StudentId = null,
    string? AssignmentId = null,
    string? Code = null);

public sealed record SubmissionRecord(
    int SubmissionId,
    string StudentId,
    string AssignmentId,
    string Status,
    DateTimeOffset SubmittedAt);
