// Publisher/Program.cs — Bước 3, 4, 7 (chế độ: normal | dup | v2)
using System.Text.Json;
using RabbitMQ.Client;
using Shared;

StudentInfo.Print();

var mode = args.Length > 0 ? args[0] : "normal";   // normal | dup | v2
var factory = new ConnectionFactory { HostName = StudentInfo.Conn };
using var conn = factory.CreateConnection();
using var ch = conn.CreateModel();

ch.ExchangeDeclare(StudentInfo.Exchange, ExchangeType.Topic, durable: true);

// 5 sự kiện: 3 về đơn hàng, 2 về người dùng
var events = new List<EventMessage>
{
    new(Guid.NewGuid().ToString(), "order.created",   "Đơn #101"),
    new(Guid.NewGuid().ToString(), "order.paid",      "Đơn #102"),
    new(Guid.NewGuid().ToString(), "order.shipped",   "Đơn #103"),
    new(Guid.NewGuid().ToString(), "user.registered", "User A"),
    new(Guid.NewGuid().ToString(), "user.login",      "User A"),
};

var props = ch.CreateBasicProperties();
props.Persistent = true;

foreach (var e in events)
{
    ch.BasicPublish(StudentInfo.Exchange, e.RoutingKey, props,
        JsonSerializer.SerializeToUtf8Bytes(e));
    Console.WriteLine($"Da phat: {e.RoutingKey}  (id={e.MessageId[..8]})");

    if (mode == "dup")   // Bước 7 / PT1: phát lại CÙNG MessageId
        ch.BasicPublish(StudentInfo.Exchange, e.RoutingKey, props,
            JsonSerializer.SerializeToUtf8Bytes(e));
}

if (mode == "v2")    // Bước 7 / PT4: phát bản MỚI cùng routing key
    foreach (var e in events.Take(2))
        ch.BasicPublish(StudentInfo.Exchange, e.RoutingKey, props,
            JsonSerializer.SerializeToUtf8Bytes(
                e with { MessageId = Guid.NewGuid().ToString() }));

Console.WriteLine($"[{mode}] Xong — kết quả nhận nằm ở cửa sổ Subscriber.");
