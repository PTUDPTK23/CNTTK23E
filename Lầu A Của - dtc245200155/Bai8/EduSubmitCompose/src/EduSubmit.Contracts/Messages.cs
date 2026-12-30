namespace EduSubmit.Contracts;

public static class MessagingNames
{
    public const string GradingQueue = "edusubmit.grading.jobs";
    public const string SubmissionEventsExchange = "edusubmit.submission.events";
    public const string SubmissionGradedRoutingKey = "submission.graded";
    public const string NotificationQueue = "edusubmit.notifications.submission-graded";

    // BT4: Analytics.Worker (hang doi rieng bind vao cung Topic Exchange)
    public const string AnalyticsGradedQueue = "edusubmit.analytics.submission-graded";
}

public sealed record SubmitAssignmentRequest(
    int AssignmentId,
    string StudentId,
    string AnswerText);

public sealed record GradingJobMessage(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    DateTimeOffset SubmittedAt);

public sealed record SubmissionGradedEvent(
    string EventId,
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    int Score,
    string Status,
    DateTimeOffset GradedAt);

public sealed record SubmissionAcceptedResponse(
    int SubmissionId,
    string Status,
    string StatusUrl,
    DateTimeOffset SubmittedAt);

public sealed record SubmissionStatusResponse(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string Status,
    DateTimeOffset SubmittedAt);

public sealed record SubmissionNotification(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    int Score,
    string Status,
    DateTimeOffset GradedAt,
    string Message);
