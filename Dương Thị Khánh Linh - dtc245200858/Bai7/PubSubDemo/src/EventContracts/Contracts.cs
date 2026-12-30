namespace EventContracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200858";
    public const string Last4 = "0858";
    public const string Tag = "[dtc245200858]";
}
public static class EventNames
{
    public const string Exchange = "demo.events";
    public static readonly string[] DefaultRoutingKeys = ["order.created", "order.paid", "order.shipped", "user.registered", "user.updated"];
}
public sealed record DemoEvent(string EventId, string EventType, string Message, string Version, DateTimeOffset Timestamp);

