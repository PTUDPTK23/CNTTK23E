using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class NotificationService(NotificationHub hub) : EduSubmit.Grpc.NotificationService.NotificationServiceBase
{
    public override Task<SendNotificationReply> SendNotification(SendNotificationRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.Message))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "student_id va message la bat buoc."));
        var id = Guid.NewGuid().ToString("N");
        hub.Publish(new Notification { NotificationId = id, StudentId = request.StudentId.Trim(), Kind = request.Kind, Message = request.Message, CreatedAt = DateTimeOffset.UtcNow.ToString("O") });
        return Task.FromResult(new SendNotificationReply { NotificationId = id, Accepted = true });
    }

    public override async Task WatchNotifications(WatchNotificationsRequest request, IServerStreamWriter<Notification> responseStream, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId)) throw new RpcException(new Status(StatusCode.InvalidArgument, "student_id khong duoc rong."));
        var subscription = hub.Subscribe(request.StudentId.Trim());
        try
        {
            await foreach (var item in subscription.Reader.ReadAllAsync(context.CancellationToken))
                await responseStream.WriteAsync(item);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested) { }
        finally { hub.Unsubscribe(subscription.Id); }
    }
}
