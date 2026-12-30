// ===== Bài 8 – Submission.RealtimeClient (từ Bài 7) =====
using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var submissionApiUrl = (args.Length > 0 ? args[0] : "http://localhost:5200").TrimEnd('/');
var notificationApiUrl = (args.Length > 1 ? args[1] : "http://localhost:5300").TrimEnd('/');
var hubUrl = $"{notificationApiUrl}/hubs/submissions";

var tcs = new TaskCompletionSource<SubmissionGradedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

await using var connection = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .WithAutomaticReconnect()
    .Build();

connection.On<SubmissionGradedEvent>("SubmissionGraded", evt =>
{
    tcs.TrySetResult(evt);
});

await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {hubUrl}");

using var http = new HttpClient { BaseAddress = new Uri(submissionApiUrl) };
var req = new CreateSubmissionRequest(1, StudentInfo.Mssv, "Bai nop tu Submission.RealtimeClient");
var response = await http.PostAsJsonAsync("/api/submissions", req);
response.EnsureSuccessStatusCode();

var created = await response.Content.ReadFromJsonAsync<SubmissionCreatedDto>()
    ?? throw new InvalidOperationException("Phan hoi rong tu Submission.Api");

Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Da nop submission {created.SubmissionId}, status={created.Status}");

await connection.InvokeAsync("SubscribeSubmission", created.SubmissionId);
Console.WriteLine($"Dang theo doi submission:{created.SubmissionId}, cho toi da 15 giay...");

using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
try
{
    var graded = await tcs.Task.WaitAsync(cts.Token);
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] SignalR: submission {graded.SubmissionId} da cham xong, score={graded.Score}");
}
catch (OperationCanceledException)
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] HET GIO CHO (15 giay): chua nhan duoc ket qua cham cho submission {created.SubmissionId}!");
}

internal sealed record SubmissionCreatedDto(int SubmissionId, string Status);
