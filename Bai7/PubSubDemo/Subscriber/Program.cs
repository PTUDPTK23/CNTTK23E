// Subscriber/Program.cs — Bước 5, 6, 7
// Chạy: dotnet run --project Subscriber -- order|user|hash   (nhận + ack)
//       dotnet run --project Subscriber -- order|user|hash bind   (chỉ tạo queue + bind, rồi thoát)
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared;

var role = args.Length > 0 ? args[0] : "order";     // order | user | hash
var bindOnly = args.Contains("bind");

var (queue, key) = role switch
{
    "order" => ("demo.subscriber.order.star", "order.*"),
    "user"  => ("demo.subscriber.user.star",  "user.*"),
    _       => ("demo.subscriber.hash",       "#"),
};

var factory = new ConnectionFactory { HostName = StudentInfo.Conn };
using var conn = factory.CreateConnection();
using var ch = conn.CreateModel();

ch.ExchangeDeclare(StudentInfo.Exchange, ExchangeType.Topic, durable: true);
ch.QueueDeclare(queue, durable: true, exclusive: false, autoDelete: false);
ch.QueueBind(queue, StudentInfo.Exchange, key);

Console.WriteLine($"[{StudentInfo.Mssv}] Subscriber '{role}' — queue: {queue} (bind: {key})");

if (bindOnly) { Console.WriteLine("Đã bind, thoát (chưa nhận)."); return; }

var seen = new HashSet<string>();          // Bước 7: chống trùng theo MessageId
var consumer = new EventingBasicConsumer(ch);
consumer.Received += (_, ea) =>
{
    var e = JsonSerializer.Deserialize<EventMessage>(ea.Body.Span)!;
    if (seen.Add(e.MessageId))
        Console.WriteLine($"  Nhan: {e.RoutingKey}  {e.Payload}  (id={e.MessageId[..8]})");
    else
        Console.WriteLine($"  Bo qua (trung id={e.MessageId[..8]})");
    ch.BasicAck(ea.DeliveryTag, false);    // Bước 6: ack sau khi xử lý
};
ch.BasicConsume(queue, autoAck: false, consumer);
Console.WriteLine("Đang chờ sự kiện... (Ctrl+C để dừng)");
Thread.Sleep(Timeout.Infinite);
