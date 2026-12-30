namespace EduSubmit.Contracts;

public static class MessagingTopology
{
    public const string GradingJobsQueue = "edusubmit.grading.jobs";
    public const string EventsExchange = "edusubmit.submission.events";
    public const string SubmissionGradedRoutingKey = "submission.graded";
    public const string NotificationQueue = "edusubmit.notifications.submission-graded";
}

public sealed record CreateSubmissionRequest(int AssignmentId, string StudentId, string AnswerText);

public sealed record SubmissionRecord(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    string Status,
    DateTimeOffset SubmittedAt);

public sealed record GradingJobMessage(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    DateTimeOffset SubmittedAt);

public sealed record SubmissionGradedEvent(
    Guid EventId,
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    int Score,
    string Status,
    DateTimeOffset GradedAt);
