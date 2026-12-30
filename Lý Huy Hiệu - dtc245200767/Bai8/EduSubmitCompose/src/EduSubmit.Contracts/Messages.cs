namespace EduSubmit.Contracts;

public static class EduSubmitTopology
{
    public const string GradingJobsQueue = "edusubmit.grading.jobs";
    public const string SubmissionEventsExchange = "edusubmit.submission.events";
    public const string NotificationGradedQueue = "edusubmit.notification.graded";
    public const string GradedRoutingKey = "submission.graded";
}

public sealed record SubmissionJob(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    DateTimeOffset CreatedAt);

public sealed record SubmissionGradedEvent(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    int Score,
    string Status,
    string Feedback,
    DateTimeOffset GradedAt);

public sealed record CreateSubmissionRequest(
    int AssignmentId,
    string StudentId,
    string AnswerText);
