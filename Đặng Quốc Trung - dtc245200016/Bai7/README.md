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

## Kết quả phá thử

| Ca | Kết quả thực tế | Giải thích | Ảnh |
|---|---|---|---|
| PT1 | `order.#` nhận `EVT-0016-b0ed85`; `order.*` không nhận. | `*` chỉ khớp một từ sau `order`; `#` khớp nhiều từ. | Chưa chụp |
| PT2 | Tắt Notification.Api, gửi bài 1607 và 1608: Ready=2, Consumers=0. Bật lại, cả hai được nhận, Ready=0. | Queue durable đã bind trước nên giữ bản sao sự kiện khi dịch vụ tắt. | Chưa chụp |
| PT3 | Tạm sửa thành `submission.grade`, worker chấm bài 1609 nhưng client timeout và GET thông báo trả 404. Khôi phục mã đúng, bài 1610 được báo qua SignalR sau 2 giây. | Routing key sai không khớp binding `submission.graded`; exchange không giữ tin không có queue nhận. | Chưa chụp |
| PT4 | Bật chống trùng: `EVT-0016-fe6d9a` được xử lý một lần, lần sau bỏ qua. Tạm vô hiệu `TryAdd`: `EVT-0016-cb8fbb` được xử lý hai lần. Mã đã khôi phục và build lại. | Giao lại tin có thể gây tính tiền hai lần nếu nghiệp vụ thanh toán thiếu idempotency. | Chưa chụp |

Kho chống trùng trong RAM chỉ có hiệu lực trong một tiến trình; khi khởi động lại, các EventId cũ bị quên. Hệ thống thực tế cần lưu khóa nghiệp vụ bền trong cơ sở dữ liệu và xử lý cùng giao dịch với nghiệp vụ.

## Kết quả từng bước

| Bước | Kết quả đã chạy |
|---|---|
| P0 | Docker Desktop 29.10.2 chạy; container `edusubmit-rabbitmq` dùng hostname `rmq-dtc245200016`, cổng 5672 và 15672. |
| P1 | Solution có đúng 3 project, build thành công. |
| P2 | In đúng MSSV, 5 routing key và mã `EVT-0016-...`. |
| P3 | Exchange `demo.events` là topic durable; khai báo fanout trả 406; tắt broker trả BrokerUnreachableException; khởi động lại chạy thành công. |
| P4 | Publisher phát 5 sự kiện; khi chưa có queue, broker không lưu sự kiện. |
| P5 | `order.*` Ready=3 và `#` Ready=5, Consumers=0; đóng kết nối thì queue exclusive autoDelete biến mất. |
| P6 | `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5; cùng EventId xuất hiện ở các bản sao; Ready và Unacked về 0. |
| P7 | Dup được ACK và bỏ qua lần hai; v2 có Priority được đọc; subscriber thứ hai cùng queue gặp RESOURCE_LOCKED. |
| E1 | Solution ban đầu có 5 project, API ở 5200/5300, build sạch. |
| E2 | Hợp đồng chung có MSSV và SubmissionIdBase=1600. |
| E3 | POST đầu tiên trả 202, id=1601 và Processing; GET 200, mã không có 404, JSON hỏng 400; job Ready=1 khi chưa có worker. |
| E4 | Worker chấm bài 1601 được 6 điểm sau 2 giây, ACK; API vẫn Processing. |
| E5 | Worker phát `submission.graded` lên topic exchange; khi chưa có binding, sự kiện không được giữ. |
| E6 | Notification.Api trả 404 trước khi chấm, 200 Graded sau khi chấm; queue thông báo durable, binding đúng và ACK. |
| E7 | SignalR negotiate trả 200; GET hub trực tiếp trả 400. |
| E8 | Client nhận 202 rồi nhận điểm qua SignalR sau khoảng 2 giây; khi worker dừng, chờ đủ 15 giây rồi timeout. |
| E9 | 8 ca REST và ca negotiate chạy thật với id=1606; mã HTTP lần lượt: 200, 200, 202, 200, 200, 404, 404, 400, 200. |

`requests.http` dùng biến phản hồi của request có tên `submit` để lấy SubmissionId thực tế. Nếu chạy riêng ca 4 hoặc 5 trước ca 3, cần chạy ca 3 trước để biến này có giá trị. Các ca trong bảng đã được chạy bằng HTTP trên localhost; ảnh VS Code REST Client còn thiếu.

## BT1 và BT3

BT1 thêm Analytics.Worker với queue durable riêng, bind cả `submission.received` và `submission.graded`. Submission.Api phát sự kiện nhận bài sau khi đưa job vào queue. Thử bài 1601: cả hai sự kiện cùng SubmissionId, thống kê tăng từ 1/0 lên 1/1. Worker chấm và Notification.Api không cần thay đổi để thêm Analytics.

BT3 ghi JSON của sự kiện đã nhận vào `src/Notification.Api/notifications.jsonl` bằng `File.AppendAllTextAsync` trước khi lưu thông báo và ACK. Thử ghi thành công với bài 1602 và 1604. Thử đường dẫn log trỏ vào thư mục: phát sinh `UnauthorizedAccessException` cho bài 1603, Notification.Api trả 404 và queue không giữ lại tin do `BasicNackAsync(requeue: false)`. Không dùng `requeue: true` ở đây vì lỗi đường dẫn cố định sẽ khiến cùng tin lỗi được giao lặp vô hạn. Dữ liệu JSONL phát sinh được bỏ qua bởi `.gitignore`.

Để Submission.Api cũng trả trạng thái Graded mà worker không gọi trực tiếp API, có thể thêm một subscriber riêng của Submission.Api vào `submission.graded`, dùng queue riêng và cập nhật kho trạng thái khi nhận sự kiện. Bài chính giữ trạng thái Processing theo yêu cầu kiểm thử E6/E9. Với hệ thống thật, trạng thái và khóa chống trùng nên lưu bền trong cơ sở dữ liệu.

## Ảnh minh chứng cần bổ sung

Chưa có ảnh `B1.png`, `B2.png`, `B3.png`, `B4.png`, `B5.png`, `B6.png`, `B7.png`, `PT1.png`, `PT2a.png`, `PT2b.png`, `PT3.png`, `PT4a.png`, `PT4b.png`. Công cụ điều khiển màn hình Windows trả lỗi native pipe, nên không thể chụp ảnh thật từ terminal, VS Code và RabbitMQ Management trong phiên này. Các kết quả trên dựa trên lệnh và HTTP đã chạy thật, chưa phải bằng chứng ảnh.

Khi chụp bổ sung, mở terminal thật trong thư mục cá nhân, hiện `git rev-parse --short HEAD`, bố trí RabbitMQ Management tại localhost:15672 và VS Code REST Client cạnh terminal tương ứng. Chụp từng ca khi tiến trình còn chạy, bảo đảm thấy MSSV, hostname, kết quả và ảnh dưới 1 MB; lưu vào `anh/` rồi nhúng từng ảnh bằng đường dẫn tương đối vào đây.

**Cần sinh viên tự đọc và xác nhận có thể giải thích:** vì sao publisher không khai báo queue, khác nhau giữa work queue và pub/sub, vì sao publish trước ACK, giới hạn chống trùng trong RAM, hậu quả xử lý thanh toán hai lần, và cách Submission.Api nhận trạng thái Graded bằng subscriber riêng.
