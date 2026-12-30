using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var baseUrl = Environment.GetEnvironmentVariable("SUBMISSION_API_URL") ?? "http://localhost:5200";
var expectedId = args.Length > 0 && int.TryParse(args[0], out var supplied) ? supplied : 85801;
var http = new HttpClient();
var notificationUrl = Environment.GetEnvironmentVariable("NOTIFICATION_API_URL") ?? "http://localhost:5300";
var connection = new HubConnectionBuilder().WithUrl($"{notificationUrl}/hubs/submissions").WithAutomaticReconnect().Build();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {notificationUrl}/hubs/submissions");
var received = new TaskCompletionSource<SubmissionNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
connection.On<SubmissionNotification>("SubmissionGraded", notification =>
{
    Console.WriteLine($"{StudentInfo.Tag} SignalR SubmissionGraded: submission={notification.SubmissionId}, score={notification.Score}, status={notification.Status}");
    received.TrySetResult(notification);
});
await connection.StartAsync();
await connection.InvokeAsync("WatchSubmission", expectedId);
Console.WriteLine($"{StudentInfo.Tag} SignalR connected; watching {expectedId}");
var request = new SubmitAssignmentRequest(7, StudentInfo.Mssv, "Bai lam mau co du do dai de kiem tra luong event grading va SignalR.");
using var response = await http.PostAsJsonAsync($"{baseUrl}/api/submissions", request);
var accepted = await response.Content.ReadFromJsonAsync<SubmissionAcceptedResponse>();
Console.WriteLine($"POST status={(int)response.StatusCode} submission={accepted?.SubmissionId} state={accepted?.Status}");
if (!response.IsSuccessStatusCode || accepted is null) return;
if (accepted.SubmissionId != expectedId) Console.WriteLine($"Canh bao: client dang nghe {expectedId}, API vua cap {accepted.SubmissionId}; khoi dong lai client voi ID tiep theo truoc khi submit.");
try { await received.Task.WaitAsync(TimeSpan.FromSeconds(20)); }
catch (TimeoutException) { Console.WriteLine($"{StudentInfo.Tag} Het thoi gian cho SignalR notification."); }
await connection.DisposeAsync();
