# Bài 7: Event-driven và Pub/Sub với RabbitMQ

- **Họ và tên:** Phan Quang Tùng
- **MSSV:** `DTC245200250`
- **Lớp:** CNTT K23E
- **Học phần:** Phát triển ứng dụng phân tán
- **RabbitMQ Node:** `rabbit@rmq-dtc245200250`
- **Mã bài nộp / Mã sự kiện theo MSSV:** `25001, 25002, ...` (`0250 × 100 + 1`) và `EVT-0250-xxxxxx`

---

## Giải thích

### Câu 1: Sự khác nhau giữa hàng đợi công việc (Bài 6) và mô hình Event-driven Pub/Sub với Topic Exchange (Bài 7)

- **Bài 6 — Hàng đợi công việc (Work Queue / Command):**
  - `Submission.Api` gửi một **mệnh lệnh** (`GradingJobMessage` — *"hãy chấm bài này"*) trực tiếp vào hàng đợi cụ thể `edusubmit.grading.jobs` (qua exchange mặc định `""`).
  - Nhiều worker cùng gắn vào **một hàng đợi chung** sẽ **chia nhau công việc** (Competing Consumers): mỗi job chỉ được giao cho **đúng 1 worker**.
  - Hàng đợi giữ tin lâu dài ngay cả khi chưa có worker nào bật.
- **Bài 7 — Pub/Sub với Topic Exchange (Event-driven):**
  - `Grading.Worker` (hay `EventPublisher`) phát một **sự kiện** ở thì quá khứ (`submission.graded`, `order.created` — *"việc này đã xảy ra"*) lên **Topic Exchange** (`edusubmit.submission.events`, `demo.events`) kèm `routingKey`. Bên phát **không biết** có bao nhiêu bên nhận hay bên nhận là ai.
  - Mỗi dịch vụ quan tâm tự tạo **hàng đợi riêng** (`edusubmit.notifications.submission-graded`, `edusubmit.analytics.submission-events`, `demo.subscriber.order.star`...) rồi `QueueBind` vào exchange theo mẫu routing key (`*` khớp đúng 1 từ, `#` khớp 0 hoặc nhiều từ).
  - Exchange **sao chép (fan-out theo routing key)** sự kiện sang mọi hàng đợi khớp mẫu: cùng một sự kiện `EVT-0250-db787e` xuất hiện ở cả `order.*` lẫn `#`, và cùng một sự kiện `submission.graded` được cả `Notification.Api` lẫn `Analytics.Worker` nhận song song mà không tranh nhau.
  - **Exchange không lưu trữ tin:** nếu phát sự kiện khi chưa có hàng đợi nào bind khớp mẫu (hoặc gõ sai routing key như `PT3`), sự kiện sẽ bị hủy bỏ ngay mà không báo lỗi.

### Câu 2: Vì sao `Grading.Worker` phải phát sự kiện `submission.graded` TRƯỚC rồi mới gọi `BasicAck` cho job chấm bài, và vì sao Subscriber cần chống xử lý trùng (Idempotency)?

1. **Thứ tự Publish sự kiện TRƯỚC → `BasicAck` job SAU:**
   - Nếu worker sập ở khoảng giữa *sau khi đã publish `submission.graded` nhưng trước khi gọi `BasicAck`*, RabbitMQ sẽ thu hồi job và giao lại cho worker khác chấm lại và phát lại sự kiện. Bên nhận có thể nhận **trùng** sự kiện (nhưng xử lý trùng **chữa được** bằng cơ chế Idempotency).
   - Ngược lại, nếu gọi `BasicAck` trước rồi mới publish sự kiện mà worker sập ngay giữa chừng, job đã bị xóa vĩnh viễn khỏi `edusubmit.grading.jobs` và sự kiện `submission.graded` **không bao giờ được phát ra** → mất kết quả chấm điểm, sinh viên chờ mãi không bao giờ nhận được thông báo.
2. **Cơ chế chống xử lý trùng (Idempotency) ở bên nhận:**
   - Vì RabbitMQ bảo đảm giao tin theo mô hình **at-least-once** (ít nhất một lần), bên nhận phải lưu lại `EventId` đã xử lý (trong bài dùng `ConcurrentDictionary<string, byte>` với `processedIds.TryAdd(evt.EventId, 0)`).
   - Khi gặp `EventId` đã tồn tại, subscriber bỏ qua xử lý nghiệp vụ nhưng **vẫn phải gọi `BasicAckAsync`** để RabbitMQ xóa bản tin trùng khỏi hàng đợi (nếu không ack thì tin sẽ bị giao lại mãi). Trong hệ thống thực tế, sổ `EventId` cần lưu trong CSDL hoặc Redis thay vì RAM để không mất khi khởi động lại tiến trình.

### Câu 3: Kiến trúc EduSubmit 7.3 — Cách `Notification.Api` kết hợp RabbitMQ và SignalR, và cách thêm dịch vụ mới không phải sửa code cũ

1. **Vai trò cầu nối của `Notification.Api` (2 vai trò trong 1 tiến trình):**
   - **Service-to-Service (RabbitMQ):** Chạy `BackgroundService` (`RabbitMqGradedEventSubscriber`) khai báo hàng đợi **bền vững** (`durable: true, exclusive: false, autoDelete: false`) tên `edusubmit.notifications.submission-graded` và bind vào `edusubmit.submission.events` với routing key `submission.graded`. Nhờ hàng đợi bền, khi `Notification.Api` tạm dừng bảo trì (`PT2`), sự kiện vẫn được giữ lại an toàn ở `Ready` để xử lý ngay khi bật lại.
   - **Service-to-Client (SignalR):** Cung cấp hub `/hubs/submissions` (`SubmissionHub`). Máy khách gọi `WatchSubmission(25001)` để gia nhập nhóm `submission:25001`. Khi `BackgroundService` nhận sự kiện từ RabbitMQ, nó lưu vào `NotificationStore` (phục vụ `GET /api/submissions/{id}/notifications`), đẩy thông báo thời gian thực qua `IHubContext<SubmissionHub>` tới đúng nhóm `submission:25001`, sau đó mới gọi `BasicAckAsync`.
2. **Mở rộng không cần sửa dịch vụ cũ (Minh chứng qua BT1 — `Analytics.Worker`):**
   - `Submission.Api` chỉ biết đẩy job (và phát `submission.received`), `Grading.Worker` chỉ phát `submission.graded` — cả hai không hề chứa một dòng code nào gọi tới `Notification.Api` hay `Analytics.Worker`.
   - Khi cần thêm dịch vụ thống kê (`Analytics.Worker`), ta chỉ tạo hàng đợi bền riêng `edusubmit.analytics.submission-events` rồi bind vào cùng exchange `edusubmit.submission.events` với `submission.received` và `submission.graded` mà **không phải sửa `Grading.Worker` hay `Notification.Api`**.
   - **Gợi ý mở rộng (đổi trạng thái `Processing` → `Graded` ở `Submission.Api` mà worker không gọi API):** Cho chính `Submission.Api` chạy thêm một `BackgroundService` tạo hàng đợi riêng (ví dụ `edusubmit.submissions.status-updater`) bind vào `edusubmit.submission.events` với routing key `submission.graded` để tự cập nhật `SubmissionStore` khi nhận sự kiện.

---

## Minh chứng chạy đúng (`B1` – `B7`)

- **B1 — RabbitMQ khởi chạy mang hostname MSSV (`rabbit@rmq-dtc245200250`) trên trang Overview `http://localhost:15672`:**

![B1](anh/B1.png)

- **B2 — `PubSubDemo`: 4 cửa sổ (Publisher phát 5 sự kiện + 3 Subscriber `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5 với `EVT-0250-xxxxxx`):**
  - Kết quả thực nghiệm đã chạy:
    - `order.*` (`demo.subscriber.order.star`): nhận 3 sự kiện `EVT-0250-db787e [order.created]`, `EVT-0250-990f98 [order.paid]`, `EVT-0250-9d7254 [order.shipped]`.
    - `user.*` (`demo.subscriber.user.star`): nhận 2 sự kiện `EVT-0250-932aec [user.registered]`, `EVT-0250-2cc8d6 [user.updated]`.
    - `#` (`demo.subscriber.hash`): nhận đủ cả 5 sự kiện với cùng `EventId` tương ứng.

- **B3 — Trang quản trị RabbitMQ: Exchange `demo.events` (type `topic`, `durable: true`) với bảng 3 Bindings (`#`, `order.*`, `user.*`) và `rabbit@rmq-dtc245200250`:**

![B3](anh/B3.png)

- **B4 — `EduSubmit 7.3` End-to-End (Submission.Api :5200, Notification.Api :5300, Grading.Worker, Submission.RealtimeClient):**
  - Kết quả thực nghiệm đã chạy:
    - Client kết nối `http://localhost:5300/hubs/submissions`, nộp bài `submissionId = 25001` (`status = Processing`) lúc `08:39:50`.
    - `Grading.Worker` chấm xong sau 2 giây (`08:39:52`), in `Da cham submission 25001: score=8. Da phat event submission.graded.`
    - `Notification.Api` nhận sự kiện và đẩy SignalR nhóm `submission:25001`.
    - Client nhận ngay: `[dtc245200250] [08:39:52] SignalR: submission 25001 da cham xong, score=8`.

- **B5 — Trang quản trị RabbitMQ tab Connections thấy đủ các kết nối mang MSSV (`Grading.Worker-dtc245200250`, `Notification.Api-dtc245200250`, `Analytics.Worker-dtc245200250`) và `rabbit@rmq-dtc245200250`:**

![B5](anh/B5.png)

- **B6 — Kiểm thử đủ 9 ca trong `EventDrivenNotificationSystem/requests.http`:**
  - Ca 1 (`GET :5200/`): `200 OK` — `Submission.Api (Bai 7) [dtc245200250] dang chay.`
  - Ca 2 (`GET :5300/`): `200 OK` — `{"service":"Notification.Api","student":"dtc245200250","status":"running"}`
  - Ca 3 (`POST :5200/api/submissions`): `202 Accepted` — `{"submissionId":25002,"status":"Processing","statusUrl":"/api/submissions/25002"}`
  - Ca 4 (`GET :5200/api/submissions/25002`): `200 OK` — `{"submissionId":25002,"status":"Processing"}`
  - Ca 5 (`GET :5300/api/submissions/25002/notifications` sau 2s): `200 OK` — `{"submissionId":25002,"studentId":"dtc245200250","score":8,"status":"Graded",...}`
  - Ca 6 (`GET :5300/api/submissions/99999/notifications`): `404 Not Found`
  - Ca 7 (`GET :5200/api/submissions/99999`): `404 Not Found`
  - Ca 8 (`POST :5200/api/submissions` JSON hỏng): `400 Bad Request`
  - Ca 9 (`POST :5300/hubs/submissions/negotiate?negotiateVersion=1`): `200 OK` (có `connectionId` và 3 transport `WebSockets`, `ServerSentEvents`, `LongPolling`).

---

## Bảng phá thử (`PT1` – `PT4`)

| Ca | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| PT1 | `PubSubDemo`: chạy song song `EventSubscriber -- "order.*"` và `EventSubscriber -- "order.#"`, sau đó phát `EventPublisher -- order.created.v2` | Routing key `order.created.v2` có 3 từ nên chỉ `order.#` (và `#`) nhận được; `order.*` sẽ không nhận được. | Publisher phát `EVT-0250-c38989 key=order.created.v2`. Cửa sổ `order.*` **không nhận gì**; cửa sổ `order.#` nhận `[dtc245200250] [08:38:29] Nhan: EVT-0250-c38989 [order.created.v2] v1.0 - Su kien order.created.v2 #1`. | Trong Topic Exchange, dấu `*` khớp **đúng 1 từ** ngăn cách bởi dấu chấm (nên `order.*` chỉ khớp khóa 2 từ như `order.created`), còn dấu `#` khớp **0 hoặc nhiều từ** nên `order.#` khớp cả khóa 3 từ `order.created.v2`. | *(Chờ ảnh Terminal Antigravity IDE `PT1.png`)* |
| PT2 | `EduSubmit`: tắt `Notification.Api`, gửi ca 3 (`POST /api/submissions`) hai lần (`25003`, `25004`), kiểm tra tab Queues (`PT2a`); sau đó bật lại `Notification.Api` (`PT2b`) | `Grading.Worker` vẫn chấm bình thường không báo lỗi; 2 sự kiện nằm chờ ở `Ready = 2` trong hàng đợi bền `edusubmit.notifications.submission-graded`. Khi bật lại `Notification.Api`, cả 2 sự kiện được kéo về xử lý và `Ready` giảm về `0`. | `PT2a`: `Grading.Worker` chấm xong `#25003`, `#25004` (`score=10`), không có lỗi nào; tab Queues hiển thị `edusubmit.notifications.submission-graded` (`durable: true`) có `Ready = 2, Unacked = 0, Total = 2`. `PT2b`: Vừa bật lại `Notification.Api`, log lập tức nhận đủ cả 2 sự kiện `25003`, `25004` (`score=10`) và tab Queues giảm về `Ready = 0, Unacked = 0`. | Khác với `P4-3` (phát khi chưa có hàng đợi bind thì mất tin), ở đây hàng đợi của `Notification.Api` đã được khai báo **bền (`durable: true, autoDelete: false`)** và bind sẵn từ trước, nên RabbitMQ tiếp tục gom sự kiện vào hàng đợi ngay cả khi `Notification.Api` tắt. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Sửa tạm trong `Grading.Worker`: `routingKey: "submission.grade"` (thiếu chữ `d`), chạy lại worker và chạy `Submission.RealtimeClient` (rồi sửa lại đúng) | Worker vẫn chấm bài và publish mà không báo lỗi; nhưng sự kiện không khớp binding `submission.graded` nên bị hủy tại exchange, khiến máy khách chờ hết 15 giây rồi báo quá giờ. | Worker in `[08:41:28] Da cham submission 25001: score=8. Da phat event submission.graded.` (không hề báo lỗi). Máy khách chờ đủ 15 giây rồi in `[dtc245200250] Qua thoi gian cho thong bao SubmissionGraded.` | Với `mandatory: false`, RabbitMQ âm thầm bỏ qua thông điệp không khớp bất kỳ binding nào trên exchange (lỗi im lặng — silent drop). Vì vậy bắt buộc phải đặt tên routing key thành hằng số dùng chung trong `EduSubmit.Contracts/Messages.cs` thay vì gõ chuỗi cứng. | *(Chờ ảnh Terminal Antigravity IDE `PT3.png`)* |
| PT4 | `PubSubDemo`: bật `order.*`, phát `-- dup` lần 1 có khối `if (!processedIds.TryAdd(...))` (`PT4a`); sau đó comment khối này và phát `-- dup` lần 2 (`PT4b`), xong bỏ comment | `PT4a`: cùng 1 `EventId` chỉ in `Nhan` 1 lần, lần 2 in `Bo qua trung lap`. `PT4b`: khi bỏ kiểm tra trùng, cùng 1 `EventId` bị in `Nhan` và xử lý đủ 2 lần. | `PT4a`: `EVT-0250-0cacda` lần 1 in `Nhan: EVT-0250-0cacda [order.paid] v1.0 - Thanh toan don hang (lan 1)`, lần 2 in `Bo qua trung lap: EVT-0250-0cacda`. `PT4b`: `EVT-0250-2bb0e2` bị xử lý cả 2 lần (`lan 1` và `lan 2 - TRUNG`). | Vì RabbitMQ giao tin *at-least-once*, nếu thiếu Idempotency khi xử lý sự kiện `"đã thanh toán"` trong hệ thống thật sẽ gây **trừ tiền 2 lần**, **xuất kho 2 đơn hàng** hoặc **gửi email/hóa đơn trùng lặp**. | *(Chờ ảnh Terminal Antigravity IDE `PT4a.png`, `PT4b.png`)* |

---

## Bài tập mở rộng (`BT1` & `BT3`)

### BT1 (Cộng điểm) — `Analytics.Worker` (Subscriber thứ ba)
- Thêm `SubmissionReceivedRoutingKey = "submission.received"`, `AnalyticsQueue = "edusubmit.analytics.submission-events"`, và `SubmissionReceivedEvent` vào `EduSubmit.Contracts/Messages.cs`.
- `Submission.Api` phát thêm sự kiện `submission.received` lên `edusubmit.submission.events` sau khi đẩy job.
- Tạo project `src/Analytics.Worker` nghe đồng thời `submission.received` và `submission.graded` trên hàng đợi bền riêng mà **không sửa `Grading.Worker` và `Notification.Api`**.
- **Kết quả chạy thực tế:**
  ```text
  [dtc245200250] Analytics.Worker dang nghe submission.received + submission.graded
  [dtc245200250] [08:39:50] submission.received  {"SubmissionId":25001,"AssignmentId":1,"StudentId":"dtc245200250",...}
  [dtc245200250]     Thong ke: da nhan 1 bai, da cham 0 bai
  [dtc245200250] [08:39:52] submission.graded    {"SubmissionId":25001,"AssignmentId":1,"StudentId":"dtc245200250","Score":8,"Status":"Graded",...}
  [dtc245200250]     Thong ke: da nhan 1 bai, da cham 1 bai
  ```

### BT3 — Câu hỏi về ghi nhật ký `notifications.jsonl`: Vì sao khi lỗi ghi tệp dùng `requeue: false` thay vì `requeue: true`?
- Nếu lỗi ghi tệp mang tính vĩnh viễn (ví dụ ổ đĩa đầy, sai đường dẫn, thiếu quyền ghi file), đặt `requeue: true` sẽ trả thông điệp về đầu hàng đợi và giao lại liên tục hàng nghìn lần/giây tạo thành **vòng lặp tin độc (poison-message loop)** làm nghẽn toàn bộ hàng đợi và tốn 100% CPU. Dùng `requeue: false` (kết hợp Dead-Letter Exchange trong hệ thống thật) giúp cô lập tin lỗi để các sự kiện khác tiếp tục được xử lý.

---

## Cấu trúc thư mục & Hướng dẫn chạy

```text
Bai7/
├── .gitignore
├── README.md
├── anh/
│   ├── B1.png, B3.png, B5.png
│   └── PT2a.png, PT2b.png
├── PubSubDemo/
│   ├── PubSubDemo.slnx
│   └── src/ (EventContracts, EventPublisher, EventSubscriber)
└── EventDrivenNotificationSystem/
    ├── EventDrivenNotificationSystem.slnx
    ├── requests.http (9 ca kiểm thử, mỗi ca có # Mong đợi:)
    └── src/ (EduSubmit.Contracts, Submission.Api, Grading.Worker, Notification.Api, Submission.RealtimeClient, Analytics.Worker)
```

```powershell
# Bước 0: Khởi chạy RabbitMQ mang MSSV
docker run -d --name edusubmit-rabbitmq --hostname rmq-dtc245200250 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management

# Phần 2: PubSubDemo
cd PubSubDemo
dotnet run --project src/EventSubscriber -- "order.*"
dotnet run --project src/EventSubscriber -- "user.*"
dotnet run --project src/EventSubscriber -- "#"
dotnet run --project src/EventPublisher

# Phần 3: EduSubmit 7.3 + BT1
cd ../EventDrivenNotificationSystem
dotnet run --project src/Submission.Api
dotnet run --project src/Notification.Api
dotnet run --project src/Grading.Worker
dotnet run --project src/Analytics.Worker
dotnet run --project src/Submission.RealtimeClient
```
