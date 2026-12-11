using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class NotificationHub
{
    private readonly ConcurrentDictionary<Guid, (string StudentId, Channel<Notification> Channel)> _watchers = new();

    public (Guid Id, ChannelReader<Notification> Reader) Subscribe(string studentId)
    {
        var channel = Channel.CreateUnbounded<Notification>();
        var id = Guid.NewGuid();
        _watchers[id] = (studentId, channel);
        return (id, channel.Reader);
    }
    public void Unsubscribe(Guid id)
    {
        if (_watchers.TryRemove(id, out var watcher)) watcher.Channel.Writer.TryComplete();
    }
    public void Publish(Notification notification)
    {
        foreach (var watcher in _watchers.Values.Where(w => w.StudentId == notification.StudentId))
            watcher.Channel.Writer.TryWrite(notification);
    }
}
