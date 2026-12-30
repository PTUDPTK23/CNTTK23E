namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200858";
    public const string Tag = "[dtc245200858]";
}

public static class MessagingNames
{
    public const string GradingQueue = "edusubmit.grading.jobs";
    public const string SubmissionEventsExchange = "edusubmit.submission.events";
    public const string NotificationQueue = "edusubmit.notifications.submission-graded";
    public const string SubmissionGradedRoutingKey = "submission.graded";
}

public sealed record SubmitAssignmentRequest(int AssignmentId, string StudentId, string AnswerText, int Priority = 1);
public sealed record GradingJobMessage(int SubmissionId, int AssignmentId, string StudentId, string AnswerText, DateTimeOffset SubmittedAt, int Priority = 1);
public sealed record SubmissionAcceptedResponse(int SubmissionId, string Status, string StatusUrl);
public sealed record SubmissionStatusResponse(int SubmissionId, string Status);
public sealed record SubmissionGradedEvent(string EventId, int SubmissionId, int AssignmentId, string StudentId, int Score, string Status, DateTimeOffset GradedAt);
public sealed record SubmissionNotification(int SubmissionId, string StudentId, int Score, string Status, DateTimeOffset GradedAt);

