// Hợp đồng dùng chung cho JOB chấm bài (Bài 6) và SỰ KIỆN chấm xong (Bài 7)
namespace EduSubmit.Contracts;

public static class MessagingNames
{
    // Hàng đợi công việc: một job -> đúng một worker
    public const string GradingQueue = "edusubmit.grading.jobs";

    // Exchange sự kiện: một sự kiện -> mọi hàng đợi đã bind
    public const string SubmissionEventsExchange = "edusubmit.submission.events";
    public const string SubmissionGradedRoutingKey = "submission.graded";

    // Hàng đợi riêng của dịch vụ thông báo
    public const string NotificationQueue = "edusubmit.notifications.submission-graded";
}

public sealed record SubmitAssignmentRequest(int AssignmentId, string StudentId, string AnswerText);

public sealed record GradingJobMessage(
    int SubmissionId, int AssignmentId, string StudentId, string AnswerText, DateTimeOffset SubmittedAt);

public sealed record SubmissionGradedEvent(
    int SubmissionId, int AssignmentId, string StudentId, int Score, string Status, DateTimeOffset GradedAt);

public sealed record SubmissionAcceptedResponse(int SubmissionId, string Status, string StatusUrl);

public sealed record SubmissionStatusResponse(int SubmissionId, string Status);

// Notification.Api đẩy bản này xuống máy khách qua SignalR
public sealed record SubmissionNotification(
    int SubmissionId, string StudentId, int Score, string Status, DateTimeOffset GradedAt);
