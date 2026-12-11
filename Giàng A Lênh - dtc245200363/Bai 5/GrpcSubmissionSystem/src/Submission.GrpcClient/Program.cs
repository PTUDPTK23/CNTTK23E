using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var grpcUrl = Environment.GetEnvironmentVariable("GRADING_URL") ?? "http://localhost:5101";
var apiUrl = Environment.GetEnvironmentVariable("SUBMISSION_URL") ?? "http://localhost:5000";
using var channel = GrpcChannel.ForAddress(grpcUrl);
var grading = new GradingService.GradingServiceClient(channel);

if (args.FirstOrDefault()?.Equals("--watch", StringComparison.OrdinalIgnoreCase) == true)
{
    var studentId = args.Skip(1).FirstOrDefault() ?? "SV001";
    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    Console.WriteLine($"Dang theo doi bai cua {studentId}; nhan Ctrl+C de dung.");
    try
    {
        using var call = grading.WatchSubmissions(new WatchRequest { StudentId = studentId }, cancellationToken: stop.Token);
        await foreach (var record in call.ResponseStream.ReadAllAsync(stop.Token))
            Console.WriteLine($"Bai {record.SubmissionId}, bai tap {record.AssignmentId}: {record.Score} diem ({record.GradedAt})");
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled) { }
    return;
}

if (args.FirstOrDefault()?.Equals("--notify", StringComparison.OrdinalIgnoreCase) == true)
{
    var studentId = args.Skip(1).FirstOrDefault() ?? "SV001";
    using var notifyChannel = GrpcChannel.ForAddress(grpcUrl);
    var client = new NotificationService.NotificationServiceClient(notifyChannel);
    var response = await client.SendNotificationAsync(new SendNotificationRequest
    {
        StudentId = studentId, Kind = NotificationKind.Announcement, Message = "Thong bao thu nghiem tu EduSubmit."
    }, deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Notification accepted={response.Accepted}, id={response.NotificationId}");
    return;
}

var sample = new GradeSubmissionRequest
{
    SubmissionId = 1001, AssignmentId = 1, StudentId = "SV001",
    AnswerText = "gRPC dung hop dong .proto de tao client stub va server stub."
};
var grade = await grading.GradeSubmissionAsync(sample, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"gRPC trực tiếp: bai {grade.SubmissionId}, {grade.Score} diem, grader={grade.Grader}");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = sample.StudentId }, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"Lich su {history.StudentId}: {history.Records.Count} bai");

// BT3: chạy đồng nhất 100 lần qua REST và gRPC; số byte là payload body + frame gRPC,
// chưa gồm TCP/TLS/HTTP headers. Thời gian phụ thuộc tải máy và cần đọc theo xu hướng.
const int count = 100;
var restRequest = new { assignmentId = sample.AssignmentId, studentId = "BENCH", answerText = sample.AnswerText };
var jsonBody = JsonSerializer.Serialize(restRequest);
var jsonRequestBytes = System.Text.Encoding.UTF8.GetByteCount(jsonBody);
long restBytes = 0;
var watch = Stopwatch.StartNew();
using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
{
    for (var i = 0; i < count; i++)
    {
        using var response = await http.PostAsJsonAsync($"{apiUrl}/api/grading", restRequest);
        var body = await response.Content.ReadAsStringAsync();
        response.EnsureSuccessStatusCode();
        restBytes += jsonRequestBytes + System.Text.Encoding.UTF8.GetByteCount(body);
    }
}
watch.Stop();
var restMs = watch.Elapsed.TotalMilliseconds;

long grpcBytes = 0;
watch.Restart();
for (var i = 0; i < count; i++)
{
    var request = new GradeSubmissionRequest
    {
        SubmissionId = 2000 + i, AssignmentId = sample.AssignmentId,
        StudentId = "BENCH", AnswerText = sample.AnswerText
    };
    var reply = await grading.GradeSubmissionAsync(request, deadline: DateTime.UtcNow.AddSeconds(3));
    grpcBytes += request.CalculateSize() + 5 + reply.CalculateSize() + 5;
}
watch.Stop();
var grpcMs = watch.Elapsed.TotalMilliseconds;
Console.WriteLine($"\nSo sanh {count} lan (payload + khung gRPC, chua tinh headers):");
Console.WriteLine($"REST JSON: {restBytes} byte, {restMs:F1} ms");
Console.WriteLine($"gRPC:      {grpcBytes} byte, {grpcMs:F1} ms");
Console.WriteLine($"gRPC/REST byte: {(double)grpcBytes / restBytes:P1}; thoi gian chi mang tinh tham khao.");
