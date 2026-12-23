# Bài thực hành 7 — Đặng Quốc Trung (dtc245200016)

## Mục tiêu và cách chạy

Bài này minh họa RabbitMQ topic exchange, work queue chấm bài, sự kiện chấm xong và thông báo SignalR. Cần .NET 10 và Docker Desktop. Khởi động broker:

```powershell
docker run -d --name edusubmit-rabbitmq --hostname rmq-dtc245200016 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Mở `http://localhost:15672` bằng `guest/guest`. Trong `PubSubDemo`, chạy ba subscriber với `order.*`, `user.*`, `#`, rồi chạy publisher. Publisher hỗ trợ `dup`, `v2`, routing key và số lượng. Trong `EventDrivenNotificationSystem`, chạy lần lượt `Submission.Api`, `Notification.Api`, `Grading.Worker`, rồi `Submission.RealtimeClient`; hai API nghe ở 5200 và 5300.

```mermaid
flowchart LR
  C[REST client] --> A[Submission.Api]
  A --> Q[grading.jobs queue]
  Q --> W[Grading.Worker]
  W --> X[submission.events topic exchange]
  X --> N[Notification.Api queue]
  N --> H[SignalR hub]
  H --> C
```

Work queue có nhiều worker cùng chia công việc từ một queue. Pub/sub chép cùng sự kiện tới từng queue đã bind với exchange. Publisher không cần biết subscriber nào tồn tại. Routing key là chủ đề khi phát; binding là mẫu đăng ký của queue. `*` khớp đúng một từ, `#` khớp không hoặc nhiều từ. ACK xác nhận xử lý thành công; NACK từ chối tin. Durable giữ định nghĩa queue hoặc exchange sau broker restart; exclusive dành riêng cho kết nối; autoDelete xóa queue khi không còn consumer/kết nối. EventId cho phép bỏ qua sự kiện giao lại; kho EventId trong RAM mất khi tiến trình tắt. Trường mới trong JSON như Priority được subscriber cũ bỏ qua, nên v2 vẫn đọc được.

## Dự đoán phá thử (ghi trước khi chạy)

| Ca | Thao tác | Dự đoán |
|---|---|---|
| PT1 | `order.*` và `order.#`, phát `order.created.v2` | `order.*` không nhận; `order.#` nhận 1 tin. |
| PT2 | Tắt Notification.Api sau khi queue đã bind, nộp 2 bài | Queue thông báo Ready=2, Consumers=0; khi bật lại cả hai được nhận và Ready=0. |
| PT3 | Tạm đổi routing key worker thành `submission.grade` | Worker chấm nhưng queue thông báo không nhận; client timeout sau 15 giây. |
| PT4 | Phát dup với và không có `TryAdd` | Có `TryAdd`: xử lý một lần; bỏ `TryAdd`: xử lý hai lần cùng EventId. |

Kết quả thực tế và ảnh sẽ được ghi sau từng thử nghiệm. Các thay đổi sai có chủ ý ở PT3/PT4 chỉ dùng tạm thời, rồi khôi phục và build lại.
