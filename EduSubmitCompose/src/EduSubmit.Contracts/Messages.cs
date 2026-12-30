namespace EduSubmit.Contracts;

public static class RabbitMqNames
{
    public const string GradingJobsQueue = "edusubmit.grading.jobs";
    public const string SubmissionEventsExchange = "edusubmit.submission.events";
    public const string SubmissionGradedRoutingKey = "submission.graded";
    public const string NotificationsQueue = "edusubmit.notifications.submission-graded";
}

public sealed record SubmissionJob(
    int SubmissionId,
    string StudentId,
    string AssignmentId,
    string Code,
    DateTimeOffset SubmittedAt);

public sealed record SubmissionGradedEvent(
    Guid EventId,
    int SubmissionId,
    string StudentId,
    string AssignmentId,
    int Score,
    string Status,
    DateTimeOffset GradedAt);
