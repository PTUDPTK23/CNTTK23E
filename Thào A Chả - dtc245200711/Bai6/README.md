# Bài 6 — Hàng đợi RabbitMQ và Worker Service

**Sinh viên:** Thào A Chả — `dtc245200711`  
**PR:** `Bai6 - DTC245200711 - Thào A Chả`

## Thành phần (2 solution, 4 project thực thi + 2 thư viện hợp đồng)

| Solution | Project | Vai trò |
|---|---|---|
| `TaskQueueDemo.slnx` | `Messaging.Contracts` | Hợp đồng dùng chung: `QueueNames.TaskQueue` (`demo.task.queue`) và `TaskMessage`. |
| `TaskQueueDemo.slnx` | `MessageSender` | Console producer gửi công việc vào `demo.task.queue` kèm mức ưu tiên 1..3. |
| `TaskQueueDemo.slnx` | `TaskProcessor` | Worker Service (`BackgroundService`) dùng `autoAck: false`, `BasicQosAsync` (prefetch 1), ack/nack 3 nhánh. |
| `AsyncQueueSubmissionSystem.slnx` | `EduSubmit.Contracts` | Hợp đồng dùng chung: `MessagingNames.GradingQueue` (`edusubmit.grading.jobs`) và 4 record DTO/message. |
| `AsyncQueueSubmissionSystem.slnx` | `Submission.Api` | Web API cổng `5000`: kiểm tra dữ liệu (BT1), cấp `submissionId`, publish JSON persistent và trả `202 Accepted`. |
| `AsyncQueueSubmissionSystem.slnx` | `Grading.Worker` | Worker console nối RabbitMQ, chấm mô phỏng 2 giây, in `priority` và chỉ `BasicAckAsync` sau khi chấm xong. |

## Giải thích (3 câu)

1. `Submission.Api` trả `202 Accepted` ngay sau khi publish thông điệp vào RabbitMQ để tách rời thời gian nhận bài (vài ms) khỏi thời gian chấm bài (2 giây ở worker); hàng đợi không làm việc chấm nhanh hơn mà chỉ chuyển thời gian chờ ra khỏi kết nối HTTP.
2. Nhờ khai báo hàng đợi bền (`durable: true`), thông điệp bền (`Persistent = true`), `autoAck: false` và `BasicQosAsync` (`prefetchCount: 1`), nhiều `Grading.Worker` có thể chạy song song để chia việc (competing consumers) và nếu một worker sập trước khi `BasicAckAsync`, thông điệp tự quay về `Ready` để worker khác nhận lại với cờ `GIAO LAI` (at-least-once).
3. Trường `Priority` (1..3, mặc định 1) được đặt ở cuối `SubmitAssignmentRequest` và `GradingJobMessage` để API kiểm tra hợp lệ (`400` nếu ngoài 1..3) và worker in log; trạng thái `GET /api/submissions/{id}` vẫn giữ `Processing` vì Bài 6 mới là luồng một chiều từ API sang worker (chưa có vòng phản hồi về API).

## Luồng xử lý 5 bước và ý nghĩa Ready / Unacked

```mermaid
sequenceDiagram
    actor SV as Sinh vien
    participant API as Submission.Api :5000
    participant RMQ as RabbitMQ :5672
    participant W as Grading.Worker
    SV->>API: 1. POST /api/submissions (JSON)
    API->>API: Validate BT1, cap submissionId
    API->>RMQ: 2. Publish persistent JSON vao edusubmit.grading.jobs
    API-->>SV: 3. 202 Accepted + statusUrl (dong bo ket thuc tai day)
    RMQ->>W: 4. Deliver cho mot worker dang ranh (Unacked = 1)
    W->>W: Cham bai 2 giay, tinh diem
    W->>RMQ: 5. BasicAckAsync sau khi cham xong (Unacked -> 0)
    SV->>API: GET /api/submissions/{id}
    API-->>SV: 200 Processing (luu tam trong RAM)
```

- **Ready:** số thông điệp đang nằm chờ trong hàng đợi trên RabbitMQ, chưa có worker nào lấy.
- **Unacked:** số thông điệp broker đã giao cho worker xử lý nhưng worker chưa gửi `BasicAckAsync` (nếu worker tắt lúc này, broker trả thông điệp từ `Unacked` về `Ready`).

## Kết quả chạy đúng

| Minh chứng | Mô tả | Ảnh |
|---|---|---|
| CD1 | Build 0 lỗi; chạy `MessageSender` + `TaskProcessor`, `Submission.Api` (`GET /` trả `Ready`) và `Grading.Worker`, tab Queues `http://localhost:15672/#/queues` hiển thị cả 2 queue ở trạng thái `Ready 0, Unacked 0`. | ![CD1](anh/CD1.png) |
| CD2 | Gửi `POST /api/submissions` (mặc định & `priority: 3`) trả `202 Accepted`, `GET /api/submissions/1001` trả `200 Processing`, `GET /api/submissions/999999` trả `404`; worker log `Da cham submission 1001` và `1002` (`priority=3`), Queues về `Ready 0, Unacked 0`. | ![CD2](anh/CD2.png) |

## Bài tập cuối chương (BT1, BT2, BT4)

- **BT1 (bắt buộc):** Đã thêm `int Priority = 1` vào cuối `SubmitAssignmentRequest` và `GradingJobMessage`; `Submission.Api` kiểm tra `assignmentId > 0`, `studentId`/`answerText` không rỗng và `Priority` trong `1..3` (sai trả `400`), `Grading.Worker` in `priority=...` khi nhận và sau khi chấm.
- **BT2 (3 worker chạy cùng lúc, gửi 10 bài `1007..1016` — số liệu chạy thật):**

| Worker | Submission ID đã chấm | Số bài |
|---|---|---:|
| `W1` | `1008`, `1012`, `1015` | 3 |
| `W2` | `1007`, `1010`, `1013`, `1016` | 4 |
| `W3` | `1009`, `1011`, `1014` | 3 |
| **Tổng** | **10 bài không trùng nhau (`1007..1016`)** | **10** |

*Giải thích BT2:* RabbitMQ mặc định phân phối theo cơ chế competing consumers (round-robin kết hợp prefetch 1) nên mỗi thông điệp chỉ được giao cho đúng một worker đang rảnh, tổng cộng 10 bài chia 3/4/3 và không bị chấm trùng.

- **BT4 (`Notification.Worker` nghe cùng queue `edusubmit.grading.jobs`):** Nếu `Notification.Worker` và `Grading.Worker` cùng consume một queue `edusubmit.grading.jobs`, RabbitMQ sẽ **chia nhau** các thông điệp (mỗi bài chỉ rơi vào một trong hai bên, bên này lấy thì bên kia mất — bài do `Notification.Worker` lấy sẽ không được chấm). **Đề xuất sửa:** tách sự kiện kết quả sang **fanout exchange** (ví dụ `edusubmit.submission.graded`): `Grading.Worker` chấm xong thì publish sự kiện `SubmissionGraded` vào fanout exchange; mỗi dịch vụ (`Notification.Worker`, `AuditLog.Worker`) khai báo một queue durable riêng và bind vào exchange đó để mọi bên đều nhận đủ bản sao.

## Bảng phá thử và minh chứng

Mã commit đối chiếu hiển thị trong ảnh: `b56853c9` (`git rev-parse --short HEAD`), thư mục `Thào A Chả - dtc245200711\Bai6`.

| Ca | Thao tác | Dự đoán | Kết quả quan sát thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| **PT1** | Gửi `POST /api/submissions` thiếu `answerText` (kèm ca `priority: 9` và JSON hỏng `{ abc`) | API kiểm tra đầu vào (BT1) sẽ từ chối trước khi gửi vào queue | API trả `400 Bad Request` (`"assignmentId, studentId va answerText la bat buoc."` / `"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."`), queue giữ `Ready 0, Unacked 0` | Validation tại producer giúp chặn dữ liệu sai ngay ở cửa vào, tránh đẩy message lỗi vào queue gây kẹt `Unacked = 1` ở worker như bản chưa validate | ![PT1](anh/PT1.png) |
| **PT2** | Dừng RabbitMQ (`rabbitmqctl stop_app`) rồi `POST /api/submissions` hợp lệ | Không nối được tới broker `localhost:5672`, API báo lỗi kết nối | API log `RabbitMQ.Client.Exceptions.BrokerUnreachableException` và trả `503 Service Unavailable` (`"RabbitMQ khong san sang."`) | Khi chuyển sang kiến trúc hàng đợi, sự phụ thuộc thời gian chuyển từ worker sang message broker | ![PT2](anh/PT2.png) |
| **PT3a** | Đặt `GRADING_DELAY_SECONDS=10` cho `W1`, gửi bài rồi dừng đột ngột `W1` trước khi ACK | Lúc `W1` đang giữ bài thì `Unacked = 1`; khi `W1` sập thì broker thu hồi về `Ready = 1` | `W1` nhận `#1003` (`cham 10s...`), khi `W1` bị kill trước ACK thì RabbitMQ Queues chuyển từ `Unacked = 1` sang `Ready = 1, Unacked = 0` | Nhờ `autoAck: false`, broker không xóa thông điệp khi giao mà đợi ACK; kết nối đóng đồng nghĩa chưa xong nên phải đưa lại hàng đợi | ![PT3a](anh/PT3a.png) |
| **PT3b** | Bật worker `W2` sau khi `W1` sập ở PT3a | `W2` sẽ nhận lại thông điệp `#1003` kèm cờ redelivered và chấm xong ACK | `W2` log `Nhan #1003 (priority=1) GIAO LAI, cham 2s...` rồi `Da cham submission 1003`, Queues về `Ready = 0, Unacked = 0` | Đảm bảo giao ít nhất một lần (**at-least-once**): không mất bài khi worker chết giữa chừng | ![PT3b](anh/PT3b.png) |
| **PT4a** | Tắt hết `Grading.Worker`, gửi liên tiếp 3 bài (`SV101`, `SV102`, `SV103`) | API vẫn nhận và trả `202` bình thường, cả 3 thông điệp xếp hàng chờ | Cả 3 `POST` đều trả `202 Accepted`; tab Queues hiển thị `edusubmit.grading.jobs` có `Ready = 3, Unacked = 0` | Tách rời thời gian (**temporal decoupling**) và hấp thụ tải khi bên xử lý tạm tắt | ![PT4a](anh/PT4a.png) |
| **PT4b** | Bật lại `Grading.Worker` (`W1`) sau PT4a | Worker tự kết nối lấy lần lượt 3 bài tồn để chấm và ACK | `W1` chấm đủ 3 bài (`1004`, `1005`, `1006`, mỗi bài 2s), tab Queues về `Ready = 0, Unacked = 0` | Hàng đợi durable + thông điệp persistent giữ nguyên việc chưa làm cho đến khi worker quay lại | ![PT4b](anh/PT4b.png) |

## Cách chạy và kiểm thử `requests.http`

```powershell
# 1. Bật RabbitMQ (Docker hoặc RabbitMQ Windows trên cổng 5672 và 15672)
docker compose up -d

# 2. Build cả 2 solution
dotnet build TaskQueueDemo.slnx
dotnet build AsyncQueueSubmissionSystem.slnx

# 3. Chạy EduSubmit (mỗi lệnh một cửa sổ PowerShell)
dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api
dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

File [`AsyncQueueSubmissionSystem/requests.http`](AsyncQueueSubmissionSystem/requests.http) có đủ 9 ca kiểm thử (kèm dòng `# Mong đợi:` trên từng request): `GET /`, nộp hợp lệ `202`, xem trạng thái `200`, ID không tồn tại `404`, thiếu `answerText` `400`, JSON hỏng `400`, `priority: 3` `202`, `priority: 9` `400`, và tắt RabbitMQ `503`.
