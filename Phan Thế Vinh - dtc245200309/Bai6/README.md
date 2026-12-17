# Bài 6: Xử lý bất đồng bộ với Hàng đợi (RabbitMQ) & Worker Service

- **Sinh viên:** Phan Thế Vinh — **MSSV:** `dtc245200309`
- **Môi trường chạy:** .NET 10, RabbitMQ chạy trực tiếp trên Windows local (cổng AMQP `5672`, Management UI `http://localhost:15672`, không dùng Docker / WSL 2).

## Cấu trúc 4 project chính
1. **`TaskQueueDemo/`**
   - `src/Messaging.Contracts/` — Hợp đồng `TaskMessage` & `RabbitMqSettings` (`demo.task.queue`)
   - `src/MessageSender/` — Producer gửi task vào `demo.task.queue` (`durable=true`, `Persistent=true`)
   - `src/TaskProcessor/` — Consumer xử lý task (`autoAck=false`, `BasicQos prefetch=1`)
2. **`AsyncQueueSubmissionSystem/`**
   - `src/EduSubmit.Contracts/` — Hợp đồng nộp/chấm bài (`Priority` 1..3)
   - `src/Submission.Api/` — Web API cổng `5000` (`GET /`, `GET /health`, `POST /api/submissions` trả `202 Accepted`, `GET /api/submissions/{id}`)
   - `src/Grading.Worker/` — Worker nền đọc từ `edusubmit.grading.jobs` (`durable=true`, `autoAck=false`, `BasicQos prefetch=1`)

---

## Hướng dẫn chạy (Windows Local RabbitMQ)
```powershell
# Kiểm tra RabbitMQ Windows Service
Get-Service RabbitMQ

# Solution 1: TaskQueueDemo
dotnet build TaskQueueDemo
dotnet run --project TaskQueueDemo/src/MessageSender -- 5
dotnet run --project TaskQueueDemo/src/TaskProcessor

# Solution 2: AsyncQueueSubmissionSystem
dotnet build AsyncQueueSubmissionSystem
dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api --urls http://localhost:5000
dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

---

## Luồng xử lý 5 bước (EduSubmit)
```text
[1. Sinh viên] --POST /api/submissions--> [2. Submission.Api (:5000)]
                                                 |
                                    (trả 202 Accepted ngay ~10ms)
                                                 |
                                   [3. Publish Persistent=true]
                                                 v
                               [4. RabbitMQ: edusubmit.grading.jobs]
                                  (Ready chờ / Unacked đang chấm)
                                                 |
                                      (deliver, prefetch=1)
                                                 v
                                      [5. Grading.Worker]
                                  (chấm 2s -> BasicAckAsync xóa job)
```

---

## Giải thích 3 câu hỏi trọng tâm

1. **Chấm một bài mất 2 giây. Cách Bài 5 (gRPC đồng bộ) và Bài 6 (hàng đợi): máy khách nhận phản hồi sau bao nhiêu mili giây? Vì sao API trả `202 Accepted` thay vì `200 OK`?**
   - **Bài 5 (đồng bộ):** Máy khách phải chờ suốt quá trình chấm, nhận `200 OK` sau khoảng **2.000+ ms**.
   - **Bài 6 (bất đồng bộ):** `Submission.Api` chỉ cấp `submissionId`, đẩy `GradingJobMessage` vào RabbitMQ rồi trả **`202 Accepted`** ngay sau khoảng **10–30 ms**.
   - **Vì sao `202 Accepted`:** `202` có nghĩa là *"đã tiếp nhận yêu cầu hợp lệ, nhưng quá trình xử lý (chấm bài) chưa xong và đang chạy ở nền"*, kèm `Location` (`/api/submissions/{id}`) để máy khách hỏi lại trạng thái sau.

2. **Dịch vụ chấm bài tắt 10 phút đúng lúc 300 sinh viên nộp bài trước hạn. Bài nộp đi đâu, có mất không? Giải thích `Ready` và `Unacked`.**
   - **Không mất:** API vẫn nhận bài và trả `202 Accepted`. Toàn bộ 300 job nằm chờ trong hàng đợi `edusubmit.grading.jobs` vì hàng đợi khai báo `durable: true` và thông điệp đặt `Persistent = true` (ghi xuống đĩa). Khi `Grading.Worker` bật lại, worker sẽ tự động lấy và chấm hết 300 bài tồn.
   - **`Ready`:** Số thông điệp đang nằm chờ trong queue, chưa giao cho worker nào.
   - **`Unacked`:** Số thông điệp đã giao cho worker xử lý nhưng worker chưa gửi `BasicAckAsync`. Nếu worker sập trước khi ACK, RabbitMQ tự trả thông điệp từ `Unacked` về lại `Ready`.

3. **Chạy 3 tiến trình chấm bài (`W1`, `W2`, `W3`) cùng lúc và gửi 10 bài. Mỗi bài được chấm mấy lần, ai chấm bài nào?**
   - **Mỗi bài được chấm đúng 1 lần** nhờ cơ chế **Competing Consumers** kết hợp `BasicQos(prefetchCount: 1)` và `autoAck: false`: worker nào rảnh thì lấy 1 bài, không trùng lặp.
   - **Kết quả đo thật BT2 (10 bài, 3 worker):**

| Worker | Số bài đã chấm | Ghi chú |
| --- | :---: | --- |
| `W1` | 3 | `prefetch=1`, không trùng bài với W2/W3 |
| `W2` | 4 | Nhận việc ngay khi rảnh |
| `W3` | 3 | `prefetch=1`, không trùng bài với W1/W2 |
| **Tổng** | **10** | **10/10 bài được chấm đúng 1 lần** |

4. **Trả lời BT4 (`Notification.Worker` nghe cùng hàng đợi `edusubmit.grading.jobs`):**
   - **Hiện tượng:** Vì dùng chung 1 hàng đợi nên RabbitMQ chia đều thông điệp (competing consumers). `Notification.Worker` lấy mất một số job khiến các bài đó không được `Grading.Worker` chấm (kẹt trạng thái `Queued`/`Processing` mãi mãi).
   - **Đề xuất cách sửa:** Chuyển sang mô hình **Pub/Sub với `fanout` exchange** (hoặc `direct`/`topic`): khi `Grading.Worker` chấm xong, phát sự kiện `SubmissionGraded` vào `fanout` exchange; `Notification.Worker` và dịch vụ ghi nhật ký mỗi bên bind một **queue riêng** vào exchange đó để mọi dịch vụ đều nhận đủ bản sao sự kiện mà không tranh giành queue chấm bài.

---

## Ảnh minh chứng chạy đúng (CD1, CD2)

### CD1 — `TaskQueueDemo` (`MessageSender` + `TaskProcessor` + `demo.task.queue`)
![CD1](anh/CD1.png)

### CD2 — `AsyncQueueSubmissionSystem` (`Submission.Api :5000` + `Grading.Worker` + `edusubmit.grading.jobs`)
![CD2](anh/CD2.png)

---

## Bảng Phá thử (PT1 – PT4)

| Ca | Thao tác phá thử | Dự đoán | Kết quả thật | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| **PT1** | Gửi `POST /api/submissions` thiếu `answerText` (trước khi thêm validation BT1) | API vẫn nhận `202`, worker gặp lỗi khi xử lý và kẹt `Unacked = 1` | API trả `202 Accepted`; worker báo `InvalidOperationException: empty AnswerText`; queue giữ `Unacked = 1` *(Sau khi hoàn thiện BT1, API kiểm tra đầu vào trả `400 Bad Request`)* | Worker ném lỗi trước khi gọi `BasicAckAsync` nên broker giữ nguyên thông điệp ở trạng thái `Unacked` | ![PT1](anh/PT1.png) |
| **PT2** | Ngắt kết nối / tắt RabbitMQ rồi gọi `POST /api/submissions` | API lỗi không kết nối được broker (`500`/`503`) | API trả `HTTP 500`, log `BrokerUnreachableException: None of the specified endpoints were reachable` | Producer phụ thuộc trực tiếp vào broker cổng `5672` để publish job | ![PT2](anh/PT2.png) |
| **PT3** | Bật `W1` (`delay=10s`), gửi 1 bài rồi tắt `W1` giữa lúc đang chấm (`PT3a`); bật `W2` (`PT3b`) | `W1` giữ `Unacked = 1`, khi tắt sẽ quay về `Ready = 1` và `W2` nhận lại với cờ `GIAO LAI` | `PT3a`: `W1` giữ `Unacked = 1`; `PT3b`: tắt `W1` -> `W2` nhận lại với log `GIAO LAI` và chấm xong (`score=63`) | Nhờ `autoAck: false`, kết nối đóng trước khi ACK khiến RabbitMQ tự requeue thông điệp | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **PT4** | Tắt `Grading.Worker`, gửi 3 bài (`PT4a`); bật lại `Grading.Worker` (`PT4b`) | 3 bài nằm chờ ở `Ready = 3`; bật lại worker sẽ chấm hết 3 bài | `PT4a`: 3 lần `202 Accepted`, `Ready = 3`; `PT4b`: worker chấm xong cả 3 bài, `Ready = 0` | Hàng đợi `durable: true` + `Persistent = true` tách rời thời gian giữa API và Worker | ![PT4a](anh/PT4a.png)<br>![PT4b](anh/PT4b.png) |
