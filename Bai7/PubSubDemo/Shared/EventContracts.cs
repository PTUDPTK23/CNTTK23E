// ===== Mã nguồn 7.1: Hợp đồng sự kiện — hai bên quy ước một lần =====
namespace EventContracts;

public static class EventNames
{
    public const string Exchange = "demo.events";
}

public static class RoutingKeys
{
    // Nhóm đơn hàng (order.*)
    public const string OrderCreated = "order.created";
    public const string OrderPaid    = "order.paid";
    public const string OrderShipped = "order.shipped";

    // Nhóm người dùng (user.*)
    public const string UserRegistered = "user.registered";
    public const string UserUpdated    = "user.updated";

    // Đủ 5 routing key — Publisher phát theo danh sách này
    public static readonly string[] All =
    [
        OrderCreated, OrderPaid, OrderShipped, UserRegistered, UserUpdated
    ];
}

public record DemoEvent(
    string EventId,      // nhận diện tin trùng lặp (Bước 7)
    string EventType,    // thường trùng routing key
    string Message,      // nội dung
    string Version,      // "1.0" | "2.0" (Bước 7b)
    DateTimeOffset Timestamp);
