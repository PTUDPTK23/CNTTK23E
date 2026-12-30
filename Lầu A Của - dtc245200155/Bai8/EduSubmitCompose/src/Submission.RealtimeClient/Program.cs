using System.Net;
using System.Net.Http.Json;
using System.Text;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

Console.OutputEncoding = Encoding.UTF8;

var submissionApiUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5200";
var notificationApiUrl = args.Length > 1 ? args[1].TrimEnd('/') : "http://localhost:5300";
var answerText = args.Length > 2
    ? args[2]
    : $"Bai nop thuc hanh Bai 8 Docker Compose cua {StudentInfo.FullName} ({StudentInfo.Mssv}) - van hanh he thong phan tan.";

using var http = new HttpClient { BaseAddress = new Uri(submissionApiUrl) };

await using var connection = new HubConnectionBuilder()
    .WithUrl($"{notificationApiUrl}/hubs/submissions")
    .WithAutomaticReconnect()
    .Build();

var gradedTcs = new TaskCompletionSource<SubmissionNotification>(TaskCreationOptions.RunContinuationsAsynchronously);

connection.On<SubmissionNotification>("SubmissionGraded", notification =>
{
    Console.WriteLine(
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] SignalR: submission {notification.SubmissionId} da cham xong, score={notification.Score}");
    gradedTcs.TrySetResult(notification);
});

await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {notificationApiUrl}/hubs/submissions");

var request = new SubmitAssignmentRequest(
    AssignmentId: 8,
    StudentId: StudentInfo.Mssv,
    AnswerText: answerText);

var postResponse = await http.PostAsJsonAsync("/api/submissions", request);
if (postResponse.StatusCode != HttpStatusCode.Accepted)
{
    Console.WriteLine($"{StudentInfo.Tag} LOI nop bai: HTTP {(int)postResponse.StatusCode} - {await postResponse.Content.ReadAsStringAsync()}");
    return;
}

var accepted = await postResponse.Content.ReadFromJsonAsync<SubmissionAcceptedResponse>();
Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da nop submission {accepted!.SubmissionId}, status={accepted.Status}");

await connection.InvokeAsync("WatchSubmission", accepted.SubmissionId);
Console.WriteLine($"{StudentInfo.Tag} Dang theo doi submission:{accepted.SubmissionId}, cho toi da 15 giay...");

var completed = await Task.WhenAny(gradedTcs.Task, Task.Delay(TimeSpan.FromSeconds(15)));
if (completed != gradedTcs.Task)
{
    Console.WriteLine($"{StudentInfo.Tag} Qua thoi gian cho thong bao SubmissionGraded.");
}
