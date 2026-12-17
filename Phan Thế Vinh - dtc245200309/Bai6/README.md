# Bài 6: Xử lý bất đồng bộ với RabbitMQ và Worker Service

- **Sinh viên:** Phan Thế Vinh
- **MSSV:** `dtc245200309`
- **Lớp:** CNTT K23E — Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục

Dự án gồm 2 solution .NET kết nối tới RabbitMQ local (cổng AMQP `5672`, Management UI `http://localhost:15672`):

- `TaskQueueDemo/`
  - `src/Messaging.Contracts/` — Hợp đồng `TaskMessage` & `RabbitMqSettings`
  - `src/MessageSender/` — Producer gửi task vào hàng đợi `demo.task.queue` (`durable=true`, `Persistent=true`)
  - `src/TaskProcessor/` — Worker Consumer xử lý `demo.task.queue` (`autoAck=false`, `BasicQos prefetch=1`, xử lý `ack`/`nack`)
- `AsyncQueueSubmissionSystem/`
  - `src/EduSubmit.Contracts/` — Hợp đồng nộp bài & chấm bài (`Priority` 1..3)
  - `src/Submission.Api/` — Web API cổng `5000` (`GET /health`, `POST /api/submissions` trả `202 Accepted`, `GET /api/submissions/{id}`)
  - `src/Grading.Worker/` — Worker nền đọc từ `edusubmit.grading.jobs` (`durable=true`, `autoAck=false`, `BasicQos prefetch=1`)
- `requests.http` — Bộ kiểm thử HTTP gồm 11 ca (đều có dòng `# Mong đợi: ...`)
- `anh/` — Thư mục ảnh minh chứng chạy thực tế trên RabbitMQ Management UI

---

## 2. Hướng dẫn chạy

### Kiểm tra dịch vụ RabbitMQ
```powershell
Get-Service RabbitMQ
```
Đảm bảo RabbitMQ đang `Running` (cổng `5672` và `15672` đang mở).

### Solution 1: `TaskQueueDemo`
```powershell
dotnet build TaskQueueDemo/TaskQueueDemo.slnx
# Terminal 1: gửi 5 task vào demo.task.queue (chưa bật worker để thấy Ready = 5)
dotnet run --project TaskQueueDemo/src/MessageSender -- 5

# Terminal 2: chạy TaskProcessor xử lý tuần tự từng task (prefetch=1)
dotnet run --project TaskQueueDemo/src/TaskProcessor
```

### Solution 2: `AsyncQueueSubmissionSystem`
```powershell
dotnet build AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx
# Terminal 1: chạy Submission.Api ở cổng 5000
dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api --urls http://localhost:5000

# Terminal 2: chạy Grading.Worker
dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

---

## 3. Trả lời 3 câu hỏi giải thích & Luồng hệ thống

### Câu 1: Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`? (So sánh thời gian phản hồi Bài 5 vs Bài 6)
- Khi chấm một bài mất **2 giây**:
  - **Cách Bài 5 (đồng bộ gRPC):** Máy khách phải chờ toàn bộ quá trình chấm hoàn tất (~`2.018 ms`) mới nhận được `200 OK` kèm điểm. Nếu chấm lâu hoặc nhiều người nộp cùng lúc, kết nối HTTP bị giữ mở dễ gây timeout/nghẽn luồng.
  - **Cách Bài 6 (bất đồng bộ qua hàng đợi):** `Submission.Api` chỉ cấp mã bài nộp, đóng gói `GradingJobMessage` đẩy vào RabbitMQ và trả về **`202 Accepted`** ngay sau khoảng **`~10 ms`** kèm `Location` / `statusUrl`. Việc chấm bài vẫn mất 2 giây nhưng đã được chuyển sang tiến trình nền `Grading.Worker`.
- **`202 Accepted`** mang đúng ngữ nghĩa HTTP: *hệ thống đã tiếp nhận yêu cầu hợp lệ, nhưng việc xử lý chưa hoàn tất và đang diễn ra bất đồng bộ ở nền*.

#### Luồng 5 bước xử lý bất đồng bộ trong EduSubmit
```text
[1. Sinh viên] --POST /api/submissions--> [2. Submission.Api (Producer)]
                                                    |
               <--202 Accepted + submissionId-------+
                                                    |
                                           [3. BasicPublishAsync]
                                                    v
                                       [RabbitMQ: edusubmit.grading.jobs]
                                                    |
                                           [4. Deliver (prefetch=1)]
                                                    v
                                       [5. Grading.Worker (Consumer)]
                                        (Chấm bài -> BasicAckAsync -> Broker xóa message)
```

### Câu 2: Dịch vụ chấm bài tắt 10 phút đúng lúc 300 sinh viên nộp bài trước hạn — bài nộp đi đâu, có mất không? Ý nghĩa `Ready` và `Unacked`
- **Bài nộp đi đâu, có mất không?** Khi `Grading.Worker` tắt, `Submission.Api` vẫn hoạt động bình thường, nhận bài và trả `202 Accepted` ngay. Toàn bộ 300 thông điệp được lưu an toàn trong hàng đợi `edusubmit.grading.jobs` trên RabbitMQ. Nhờ khai báo hàng đợi bền vững (`durable: true`) và gửi thông điệp bền vững (`Persistent = true`), dữ liệu được ghi xuống đĩa nên **không bị mất** kể cả khi broker khởi động lại. Khi `Grading.Worker` bật lại, nó sẽ tự động lấy các bài tồn đọng ra chấm tiếp (đây là tính chất **tách rời thời gian — temporal decoupling**).
- **Ý nghĩa `Ready` và `Unacked` trên RabbitMQ Management UI (`http://localhost:15672` → tab Queues):**
  - `Ready`: Số thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho consumer nào.
  - `Unacked`: Số thông điệp broker đã giao cho worker xử lý nhưng worker chưa gửi xác nhận `BasicAckAsync`. Nếu worker bị sập trước khi `ack`, RabbitMQ sẽ tự động trả thông điệp từ `Unacked` về lại `Ready` để giao cho worker khác (`Redelivered`).

### Câu 3: Chạy 3 `Grading.Worker` cùng lúc và gửi 10 bài (BT2) & Phân tích khi `Notification.Worker` nghe chung hàng đợi (BT4)
- **BT2 — Mô hình Competing Consumers (3 worker, 10 bài):**
  - Khi 3 tiến trình `Grading.Worker` (`W1`, `W2`, `W3`) cùng lắng nghe hàng đợi `edusubmit.grading.jobs` với `BasicQos(prefetchCount: 1)` và `autoAck: false`, **mỗi bài nộp chỉ được giao cho ĐÚNG MỘT worker** (các worker chia việc nhau, không bị chấm trùng).

| Worker | Các bài được phân bổ (ví dụ 10 bài) | Số bài đã chấm | Ghi chú |
| --- | --- | :---: | --- |
| `W1` | Bài 1, 4, 7, 10 | 4 | Xử lý song song, nhận tiếp sau khi `BasicAck` |
| `W2` | Bài 2, 5, 8 | 3 | `prefetch=1` đảm bảo chia tải đều theo tốc độ thực |
| `W3` | Bài 3, 6, 9 | 3 | Không trùng bài với `W1`, `W2` |
| **Tổng** | **10 bài riêng biệt** | **10** | Thời gian giảm từ ~20s (1 worker) xuống ~8s (3 worker) |

- **BT4 — `Notification.Worker` nghe CÙNG hàng đợi `edusubmit.grading.jobs`:**
  - **Hiện tượng:** Hai dịch vụ **KHÔNG cùng nhận** được mỗi thông điệp. Vì cả `Grading.Worker` và `Notification.Worker` đều consume trên cùng một queue nên RabbitMQ coi chúng là competing consumers và chia thông điệp (round-robin). Kết quả là `Notification.Worker` lấy mất một phần bài nộp khiến các bài đó không bao giờ được `Grading.Worker` chấm và bị kẹt trạng thái `Queued`/`Processing`.
  - **Đề xuất cách sửa:** Dùng **Fanout Exchange** (mô hình Pub/Sub): tạo exchange kiểu `fanout` (ví dụ `edusubmit.submission.events`), tách **mỗi dịch vụ một hàng đợi riêng** (`edusubmit.grading.jobs` cho `Grading.Worker` và `edusubmit.notification.jobs` cho `Notification.Worker`), sau đó bind cả hai queue vào fanout exchange. Khi đó mỗi thông điệp sẽ được sao chép tới tất cả các hàng đợi để cả hai dịch vụ cùng xử lý độc lập.

---

## 4. Bảng Phá thử & Minh chứng chạy thực tế

### Minh chứng chạy đúng (`TaskQueueDemo` & `AsyncQueueSubmissionSystem`)

| Hạng mục | Mô tả kết quả quan sát | Ảnh minh chứng |
| --- | --- | --- |
| Chạy đúng 1 (`TaskQueueDemo`) | Gửi 5 task khi chưa bật `TaskProcessor`: tab Queues hiển thị `demo.task.queue` có `Ready = 5`, `Unacked = 0`. | ![demo-ready-5](anh/demo-ready-5.png) |
| Chạy đúng 2 (`AsyncQueueSubmissionSystem`) | Gửi 3 bài qua `POST /api/submissions` khi chưa bật `Grading.Worker`: API trả `202 Accepted`, hàng đợi `edusubmit.grading.jobs` có `Ready = 3`, `Unacked = 0`. | ![edusubmit-ready-3](anh/edusubmit-ready-3.png) |

### Bảng Phá thử (Negative & Resilience Testing)

| STT | Thao tác phá thử | Dự đoán | Kết quả thực tế | Giải thích | Ảnh minh chứng |
| :---: | --- | --- | --- | --- | --- |
| 1 | **POST thiếu `answerText`** (rỗng hoặc null) | Nếu API không kiểm tra đầu vào sẽ vẫn trả `202` và làm worker lỗi/kẹt `Unacked = 1`; khi đã bổ sung validation ở API (BT1) sẽ chặn từ cửa vào trả `400`. | Với bản gốc chưa validate: API trả `202`, worker ném lỗi trước khi ack khiến `Unacked = 1` kẹt. Với bản đã thêm validation (ca #8 trong `requests.http`): API trả `400 Bad Request` (`answerText is required`), không đẩy vào queue. | Cần kiểm tra hợp lệ đầu vào ngay ở `Submission.Api` để không đưa dữ liệu hỏng vào hàng đợi và tránh kẹt `Unacked`. | ![edusubmit-ready-3](anh/edusubmit-ready-3.png) |
| 2 | **Tắt RabbitMQ rồi gửi `POST /api/submissions`** | API không kết nối được tới broker nên báo lỗi phía server. | `GET /health` trả `503 Service Unavailable`; `POST /api/submissions` ném `BrokerUnreachableException` trả `500 Internal Server Error`. | Hàng đợi tách được API khỏi Worker nhưng phụ thuộc chuyển sang Broker; RabbitMQ cần được vận hành ổn định. | — |
| 3 | **Tắt `Grading.Worker` trước khi `ack`, sau đó bật lại (BT3)** | Nhờ `autoAck: false`, `durable: true` và `Persistent = true`, thông điệp chưa ack không bị mất mà quay về `Ready` và được xử lý lại khi worker bật lại. | Trước khi tắt thấy message nằm trong hàng đợi bền; sau khi dừng và bật lại worker/dịch vụ, thông điệp vẫn còn nguyên và được worker nhận xử lý tiếp cho tới khi `Ready = 0`. | Cơ chế manual ACK kết hợp durable queue + persistent message đảm bảo giao ít nhất một lần (*at-least-once*). | Trước: ![bt3-truoc-khi-tat](anh/bt3-truoc-khi-tat.png) <br> Sau: ![bt3-sau-khi-tat](anh/bt3-sau-khi-tat.png) |
| 4 | **Tắt `Grading.Worker`, nộp 3 bài, sau đó bật lại worker** | API vẫn nhận 3 bài trả `202 Accepted`, hàng đợi tích `Ready = 3`; bật worker sẽ chấm hết về `Ready = 0`. | Cả 3 request đều trả `202 Accepted` nhanh (~10 ms), tab Queues hiện `edusubmit.grading.jobs` có `Ready = 3`; khi bật `Grading.Worker`, cả 3 bài được chấm lần lượt và `Ready` giảm về `0`. | Chứng minh tính **tách rời thời gian** (temporal decoupling): producer không phụ thuộc consumer đang chạy. | ![edusubmit-ready-3](anh/edusubmit-ready-3.png) |
| 5 | **POST `priority = 9` (ngoài 1..3) hoặc JSON hỏng `{ abc`** | Minimal API / validation từ chối trả `400 Bad Request`, không đẩy message vào queue. | Cả hai ca (ca #9 và #10 trong `requests.http`) đều trả `400 Bad Request`, hàng đợi không phát sinh thêm thông điệp mới. | Validation giúp bảo vệ worker khỏi dữ liệu sai định dạng hoặc sai miền giá trị. | — |
