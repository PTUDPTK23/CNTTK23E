using System.Net.Http.Json;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var submissionApiUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5200";
var notificationApiUrl = args.Length > 1 ? args[1].TrimEnd('/') : "http://localhost:5300";
var hubUrl = $"{notificationApiUrl}/hubs/submissions";

var tcs = new TaskCompletionSource<SubmissionGradedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

await using var connection = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .WithAutomaticReconnect()
    .Build();

connection.On<SubmissionGradedEvent>("SubmissionGraded", ev =>
{
    tcs.TrySetResult(ev);
});

await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {hubUrl}");

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
var response = await http.PostAsJsonAsync($"{submissionApiUrl}/api/submissions", new
{
    studentId = StudentInfo.Mssv,
    assignmentId = "Bai8",
    code = "Console.WriteLine(\"Hello EduSubmit\");"
});

response.EnsureSuccessStatusCode();
using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
var submissionId = doc.RootElement.GetProperty("submissionId").GetInt32();
var status = doc.RootElement.GetProperty("status").GetString();

Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da nop submission {submissionId}, status={status}");

await connection.InvokeAsync("SubscribeSubmission", submissionId);
Console.WriteLine($"{StudentInfo.Tag} Dang theo doi submission:{submissionId}, cho toi da 15 giay...");

var completed = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(15)));
if (completed == tcs.Task)
{
    var ev = await tcs.Task;
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] SignalR: submission {ev.SubmissionId} da cham xong, score={ev.Score}");
}
else
{
    Console.WriteLine($"{StudentInfo.Tag} Qua thoi gian cho thong bao SubmissionGraded.");
}
