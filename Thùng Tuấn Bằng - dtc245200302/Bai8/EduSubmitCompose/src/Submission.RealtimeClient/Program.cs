using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var submissionApiUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5200";
var notificationApiUrl = args.Length > 1 ? args[1].TrimEnd('/') : "http://localhost:5300";
var hubUrl = $"{notificationApiUrl}/hubs/submissions";

var gradedTcs = new TaskCompletionSource<SubmissionGradedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

await using var connection = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .WithAutomaticReconnect()
    .Build();

connection.On<SubmissionGradedEvent>("SubmissionGraded", ev =>
{
    gradedTcs.TrySetResult(ev);
});

await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {hubUrl}");

using var http = new HttpClient { BaseAddress = new Uri(submissionApiUrl), Timeout = TimeSpan.FromSeconds(10) };
var response = await http.PostAsJsonAsync("/api/submissions", new CreateSubmissionRequest(
    AssignmentId: 1,
    StudentId: StudentInfo.Mssv,
    AnswerText: "Bai nop tu Submission.RealtimeClient trong Docker Compose."));

response.EnsureSuccessStatusCode();
var submitted = await response.Content.ReadFromJsonAsync<SubmissionRecord>();
if (submitted is null)
{
    Console.WriteLine($"{StudentInfo.Tag} Khong doc duoc phan hoi tu Submission.Api.");
    return 1;
}

Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da nop submission {submitted.SubmissionId}, status={submitted.Status}");

await connection.InvokeAsync("WatchSubmission", submitted.SubmissionId);
Console.WriteLine($"{StudentInfo.Tag} Dang theo doi submission:{submitted.SubmissionId}, cho toi da 15 giay...");

var completed = await Task.WhenAny(gradedTcs.Task, Task.Delay(TimeSpan.FromSeconds(15)));
if (completed == gradedTcs.Task)
{
    var ev = await gradedTcs.Task;
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] SignalR: submission {ev.SubmissionId} da cham xong, score={ev.Score}");
    return 0;
}

Console.WriteLine($"{StudentInfo.Tag} Qua thoi gian cho thong bao SubmissionGraded.");
return 1;
