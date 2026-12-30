using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;
using System.Net.Http.Json;

var api = args.FirstOrDefault() ?? "http://localhost:5200";
var notification = args.Skip(1).FirstOrDefault() ?? "http://localhost:5300";
var hub = new HubConnectionBuilder().WithUrl($"{notification.TrimEnd('/')}/hubs/submissions").WithAutomaticReconnect().Build();
var scored = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
hub.On<SubmissionNotification>("SubmissionGraded", n =>
{
    Console.WriteLine($"{StudentInfo.Tag} SignalR: submission {n.SubmissionId} da cham xong, score={n.Score}");
    scored.TrySetResult(true);
});
await hub.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {notification}");
using var http = new HttpClient();
var accepted = await http.PostAsJsonAsync($"{api}/api/submissions", new SubmitAssignmentRequest(1, StudentInfo.Mssv, "Su kien pub sub ket noi cac dich vu phan tan bang RabbitMQ exchange."));
accepted.EnsureSuccessStatusCode();
var response = (await accepted.Content.ReadFromJsonAsync<SubmissionAcceptedResponse>())!;
await hub.InvokeAsync("WatchSubmission", response.SubmissionId);
Console.WriteLine($"{StudentInfo.Tag} Da nop {response.SubmissionId}; cho thong bao toi da 15 giay.");
try { await scored.Task.WaitAsync(TimeSpan.FromSeconds(15)); }
catch (TimeoutException) { Console.WriteLine("Het thoi gian cho thong bao."); }
await hub.DisposeAsync();
