# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service (RabbitMQ)

- **Họ và tên:** Phan Quang Tùng
- **MSSV:** `dtc245200250`
- **Lớp:** CNTT K23E
- **Học phần:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục Bài 6

```text
Bai6/
├── README.md
├── anh/
│   ├── CD1.png                       # Chạy đúng Submission.Api + Grading.Worker + RabbitMQ 15672
│   ├── CD2.png                       # Chạy đúng TaskQueueDemo (MessageSender + TaskProcessor) + 15672
│   ├── PT1.png                       # Phá thử 1: Gửi thiếu answerText (API 202, worker lỗi, Unacked 1)
│   ├── PT2.png                       # Phá thử 2: Tắt RabbitMQ rồi POST (500 BrokerUnreachableException)
│   ├── PT3a.png                      # Phá thử 3 (trước): Tắt W1 giữa lúc chấm (Unacked 1 -> Ready 1)
│   ├── PT3b.png                      # Phá thử 3 (sau): Bật W2 nhận [GIAO LAI] -> Ready 0, Unacked 0
│   ├── PT4a.png                      # Phá thử 4 (trước): Tắt worker, nộp 3 bài -> Ready 3, Unacked 0
│   ├── PT4b.png                      # Phá thử 4 (sau): Bật lại worker chấm hết 3 bài -> Ready 0
│   └── (các ảnh chi tiết bổ sung b1..b4, e1..e5)
├── TaskQueueDemo/
│   ├── .gitignore
│   ├── TaskQueueDemo.slnx
│   └── src/
│       ├── Messaging.Contracts/      # QueueNames.TaskQueue ("demo.task.queue"), TaskMessage
│       ├── MessageSender/            # Producer gửi lô công việc, lỗi tạm thời, tin hỏng, độ ưu tiên
│       └── TaskProcessor/            # Worker Service (BackgroundService) + BasicQos + Ack/Nack
└── AsyncQueueSubmissionSystem/
    ├── .gitignore
    ├── AsyncQueueSubmissionSystem.slnx
    ├── requests.http                 # 10 kịch bản kiểm thử REST API (mỗi ca đều có dòng # Mong đợi:)
    └── src/
        ├── EduSubmit.Contracts/      # MessagingNames.GradingQueue ("edusubmit.grading.jobs"), DTOs (BT1 Priority)
        ├── Submission.Api/           # Minimal API (:5000) nhận bài, trả 202 Accepted + đẩy RabbitMQ
        └── Grading.Worker/           # Worker chấm bài nền (~2s/bài), BasicQos(1), manual BasicAck
```

---

## 2. Hướng dẫn chạy nhanh

### Bước 1: Khởi chạy RabbitMQ Broker bằng Docker
```powershell
docker run -d --name edusubmit-rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```
- Cổng AMQP cho ứng dụng .NET: `localhost:5672`
- Cổng giao diện quản trị (Management UI): `http://localhost:15672` (tài khoản mặc định: `guest` / `guest`)

### Phần 1: Chạy `TaskQueueDemo`
```powershell
cd TaskQueueDemo
dotnet build TaskQueueDemo.slnx

# Gửi 5 việc vào hàng đợi demo.task.queue
dotnet run --project src/MessageSender -- 5

# Mở 2 cửa sổ chạy 2 Worker chia việc song song
dotnet run --project src/TaskProcessor -- --Worker:Name=W1
dotnet run --project src/TaskProcessor -- --Worker:Name=W2

# Thử nghiệm nhánh Nack (requeue=true), tin hỏng (requeue=false) và việc gấp (priority=3 -> 1s)
dotnet run --project src/MessageSender -- 1 tam-thoi
dotnet run --project src/MessageSender -- hong
dotnet run --project src/MessageSender -- 2 gap 3
```

### Phần 2: Chạy `AsyncQueueSubmissionSystem` (EduSubmit)
```powershell
cd AsyncQueueSubmissionSystem
dotnet build AsyncQueueSubmissionSystem.slnx

# Cửa sổ 1: Chạy cổng tiếp nhận bài nộp tại http://localhost:5000
dotnet run --project src/Submission.Api

# Cửa sổ 2 (và 3, 4 khi thử BT2): Chạy Worker chấm bài nền
dotnet run --project src/Grading.Worker -- W1
```

---

## 3. Minh chứng chạy đúng (`CD1`, `CD2`) và Thực hành từng bước

### 3.1. `CD1` — Chạy đúng `Submission.Api`, `Grading.Worker` và RabbitMQ Management `15672` (Tab Queues)
- `Submission.Api` chạy tại `http://localhost:5000`, nhận `POST /api/submissions` trả `202 Accepted` (~105 ms) và đẩy thông điệp bền vững vào `edusubmit.grading.jobs`.
- `Grading.Worker (W1)` kéo từng bài nộp, chấm điểm 2 giây/bài, in `"Da cham submission ..."` kèm `priority` và `BasicAck`, trên giao diện RabbitMQ `http://localhost:15672/#/queues` hiển thị `Ready = 0, Unacked = 0`:

![CD1](anh/CD1.png)

### 3.2. `CD2` — Chạy đúng `TaskQueueDemo` (`MessageSender` + `TaskProcessor`) và `BT2` 3 Worker trên `15672`
- `MessageSender` gửi lô 5 việc, việc lỗi tạm thời (`tam-thoi` -> `nack, requeue=true` -> `[GIAO LAI]` -> `ack`), tin hỏng (`hong` -> `nack, requeue=false`) và việc khẩn (`priority = 3` -> `1s`).
- Hai worker `W1` và `W2` cùng nghe `demo.task.queue` (`prefetchCount = 1`) chia việc đồng đều, không trùng lặp:

![CD2](anh/CD2.png)

### 3.3. Chi tiết bổ sung từng bước thực hành (`b1..b4`, `e1..e5`)
- Khởi chạy RabbitMQ trên Docker (`5672` & `15672`): ![Bước 1](anh/b1-rabbitmq-docker-15672.png)
- `TaskQueueDemo` gửi 5 việc khi chưa bật worker (`Ready = 5, Unacked = 0`): ![Bước 2-4](anh/b2-taskqueuedemo-ready5.png)
- `AsyncQueueSubmissionSystem` BT2 — 3 `Grading.Worker` (`W1`, `W2`, `W3`) xử lý đồng thời 10 bài nộp (`1001..1010`): ![BT2](anh/e3-bt2-ba-worker-10-bai.png)
- `AsyncQueueSubmissionSystem` BT4 — `Notification.Worker` tranh tin khi nghe chung hàng đợi: ![BT4](anh/e5-bt4-notification-va-phathu.png)

---

## 4. Giải thích lý thuyết & Kiến trúc hệ thống

### 4.1. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK` hoặc `201 Created`?
- **`200 OK`** mang ngữ nghĩa yêu cầu đã được **xử lý hoàn tất** ngay trong chu kỳ HTTP hiện tại (ví dụ đã chấm xong và có điểm số cuối cùng). Tại thời điểm `Submission.Api` phản hồi, bài nộp mới chỉ được xếp vào hàng đợi chứ chưa hề được chấm.
- **`201 Created`** thường dùng khi tài nguyên mục tiêu đã được khởi tạo hoàn chỉnh ở trạng thái sẵn sàng khai thác ngay.
- **`202 Accepted`** (RFC 9110) diễn đạt chính xác nhất bản chất bất đồng bộ: *"Yêu cầu hợp lệ, hệ thống đã tiếp nhận và cam kết đưa vào hàng đợi xử lý nền, nhưng quá trình chấm điểm chưa hoàn tất"*. Kèm theo mã `202`, API trả về `status: "Processing"` và header `Location: /api/submissions/{id}` để client chủ động tra cứu trạng thái về sau.

### 4.2. Sơ đồ luồng 5 bước (Phân biệt đoạn Đồng bộ và đoạn Bất đồng bộ)

```mermaid
sequenceDiagram
    participant C as Client (Sinh viên)
    participant API as Submission.Api (:5000)
    participant MQ as RabbitMQ (edusubmit.grading.jobs)
    participant W as Grading.Worker (W1..Wn)

    rect rgb(225, 245, 254)
    Note over C,MQ: ĐOẠN ĐỒNG BỘ (~105 ms - Client đang chờ phản hồi HTTP)
    C->>API: ① POST /api/submissions (JSON bài nộp)
    API->>API: Validate dữ liệu & cấp submissionId (Processing)
    API->>MQ: ③ BasicPublish (GradingJobMessage JSON, Persistent=true)
    API-->>C: ② 202 Accepted + Location: /api/submissions/{id}
    end

    rect rgb(232, 245, 233)
    Note over MQ,W: ĐOẠN BẤT ĐỒNG BỘ (Tách rời thời gian - Client đã thoát kết nối)
    MQ->>W: ④ Deliver message (BasicQos prefetchCount = 1)
    W->>W: ⑤ Chấm điểm bài nộp (~2 giây/bài) & in kết quả
    W->>MQ: ⑤ BasicAck (Xác nhận hoàn tất -> RabbitMQ xóa tin khỏi hàng đợi)
    end
```

- **Đoạn đồng bộ (Bước ① – ③ – ②):** Diễn ra trong phạm vi một request HTTP ngắn (~105 ms). `Submission.Api` kiểm tra đầu vào, đẩy thông điệp bền vững sang RabbitMQ rồi giải phóng kết nối cho sinh viên ngay lập tức.
- **Đoạn bất đồng bộ (Bước ④ – ⑤):** Diễn ra độc lập hoàn toàn ở hậu trường. Kể cả khi `Grading.Worker` đang bận hoặc tạm thời tắt để bảo trì, bài nộp vẫn nằm an toàn trong RabbitMQ và sẽ được xử lý ngay khi có worker rảnh.

### 4.3. Ý nghĩa hai con số `Ready` và `Unacked` trên RabbitMQ (`15672` / `rabbitmqctl`)
| Chỉ số | Tên đầy đủ | Ý nghĩa vận hành thực tế |
| :--- | :--- | :--- |
| **`Ready`** | `messages_ready` | Số thông điệp đang nằm chờ trong hàng đợi trên broker, **chưa giao cho bất kỳ worker nào** (hoặc vừa được broker thu hồi về sau khi worker giữ tin bị sập / gọi `BasicNack(requeue: true)`). `Ready` tăng cao báo hiệu tốc độ gửi đang vượt tốc độ xử lý của dàn worker. |
| **`Unacked`** | `messages_unacknowledged` | Số thông điệp RabbitMQ **đã đẩy xuống worker** (worker đang xử lý giữa chừng) nhưng broker **chưa nhận lại tín hiệu `BasicAck`**. RabbitMQ chưa xóa các tin này: nếu kênh TCP của worker đứt trước khi `BasicAck`, toàn bộ tin `Unacked` của worker đó sẽ tự động chuyển ngược về `Ready` để giao lại cho worker khác. |

### 4.4. Trả lời 3 câu hỏi mở đầu & 4 câu hỏi tự kiểm tra Phần 1

1. **Giờ khóa sổ có 300 sinh viên bấm nộp trong 10 giây, mỗi bài chấm 2 giây: chuyện gì xảy ra nếu `Submission.Api` gọi thẳng `GradingService` đồng bộ?**
   - Tổng công việc chấm cần `300 × 2 = 600` giây CPU/IO chờ. Khi gọi đồng bộ (REST hoặc gRPC trực tiếp), hàng trăm request HTTP bị giữ treo đồng thời trên `Submission.Api`, gây cạn kiệt thread pool / kết nối socket, làm phần lớn sinh viên gặp lỗi **HTTP Timeout (`504`/`503`)** và cả hệ thống tê liệt dù thao tác "ghi nhận bài nộp" lẽ ra chỉ tốn vài mili-giây.
2. **Nếu `GradingService` khởi động lại 15 giây đúng lúc sinh viên bấm nộp thì bài nộp đi đâu?**
   - Trong mô hình gọi trực tiếp, `Submission.Api` văng lỗi kết nối ngay lập tức (`500`/`503`) và bài nộp bị thất lạc nếu sinh viên không nộp lại. Ngược lại, khi đặt RabbitMQ ở giữa, `Submission.Api` vẫn đẩy bài vào hàng đợi bền vững (`durable: true`, `Persistent: true`) và trả `202 Accepted` bình thường; 15 giây sau khi `Grading.Worker` sống lại, nó tự kéo toàn bộ bài tồn đọng ra chấm, không mất bài nào.
3. **Nên bắt sinh viên chờ chấm xong mới trả HTTP hay nhận bài trả mã ngay rồi chấm nền?**
   - Phải **nhận bài, lưu bền vững vào hàng đợi và trả ngay `202 Accepted`**, sau đó chấm nền qua `Grading.Worker`. Cách này tách rời (decouple) tốc độ tiếp nhận yêu cầu khỏi tốc độ xử lý nặng và giúp hệ thống chịu được tải đột biến (traffic spike).
4. **4 câu tự kiểm tra Phần 1 (Slide 24–25):**
   - *Tắt `Grading.Worker` 30 giây trong khi 20 sinh viên nộp bài:* 20 sinh viên vẫn nhận `202 Accepted`; 20 thông điệp xếp hàng ở trạng thái `Ready = 20` trong `edusubmit.grading.jobs` và được chấm sạch ngay khi worker bật lại.
   - *`autoAck: true` và worker sập ở giây thứ 1:* **Mất vĩnh viễn bài nộp đó**, vì RabbitMQ đã xóa thông điệp ngay khoảnh khắc đẩy khỏi hàng đợi mà không chờ worker chấm xong.
   - *2 worker xử lý 10 việc nhưng quên `BasicQos(prefetchCount: 1)` (mặc định không giới hạn):* RabbitMQ đẩy dồn gần như cả 10 thông điệp vào bộ đệm RAM của worker kết nối đầu tiên (`W1`), khiến `W1` làm hết 20 giây còn `W2` ngồi không (mất tác dụng chia tải công bằng).
   - *Tin JSON hỏng mà gọi `BasicNack(requeue: true)`:* Tạo ra **vòng lặp vô hạn (poison-message loop)** — tin hỏng quay lại đầu hàng đợi, giao lại ngay cho worker, lại lỗi parse JSON, lại `requeue: true` hàng nghìn lần mỗi giây làm nghẽn cứng hàng đợi và đốt 100% CPU.

---

## 5. Kết quả 4 Bài tập mở rộng EduSubmit (BT1 – BT4)

### 5.1. BT1 — Thêm mức ưu tiên `Priority` (`1..3`)
- Mở rộng `SubmitAssignmentRequest` và `GradingJobMessage` trong `EduSubmit.Contracts/Messages.cs` với tham số `int Priority = 1`.
- Tại `Submission.Api`: kiểm tra chặt `request.Priority is < 1 or > 3` -> trả ngay `400 Bad Request` với thông báo `{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}`.
- Tại `Grading.Worker`: đọc và in rõ `priority` trên cả dòng nhận việc lẫn dòng hoàn tất:
  `[08:53:59] [W1] Da cham submission 1004: score=8, student=dtc245200250, priority=3 (tong=4)`.

### 5.2. BT2 — Bảng thống kê thực nghiệm 3 `Grading.Worker` xử lý 10 bài nộp (`1001..1010`)
- Cấu hình: Chạy đồng thời 3 tiến trình `Grading.Worker` (`W1`, `W2`, `W3`) cùng nghe hàng đợi `edusubmit.grading.jobs` với `BasicQos(prefetchCount: 1)`, thời gian chấm `2 giây/bài`.
- Trạng thái hàng đợi ghi nhận ngay giữa đợt chấm: **`messages_ready = 7, messages_unacknowledged = 3, consumers = 3`**.

| Worker | Danh sách `SubmissionId` đã chấm | Số lượng bài | Mốc thời gian thực thi | Trùng lặp / Bỏ sót |
| :--- | :--- | :---: | :---: | :---: |
| **`W1`** | `1002`, `1005`, `1009` | **3 bài** | `08:54:33` → `08:54:39` (6s) | Không |
| **`W2`** | `1001`, `1004`, `1007`, `1010 (priority=3)` | **4 bài** | `08:54:33` → `08:54:41` (8s) | Không |
| **`W3`** | `1003`, `1006`, `1008` | **3 bài** | `08:54:33` → `08:54:39` (6s) | Không |
| **Tổng cộng** | **Đủ 10 bài (`1001` → `1010`)** | **10 bài** | **Hoàn tất trong `8 giây`** *(so với `20 giây` nếu chạy 1 worker)* | **0 trùng, 0 sót** |

- **Giải thích cơ chế:** Đây là mẫu **Competing Consumers** kết hợp **Fair Dispatch (`BasicQos(prefetchCount: 1)`)**. Mỗi thông điệp trong một hàng đợi chỉ được RabbitMQ giao cho **duy nhất một consumer**. Nhờ `prefetchCount = 1`, RabbitMQ không giao thông điệp mới cho một worker chừng nào worker đó chưa gửi `BasicAck` cho bài hiện tại (`Unacked` tối đa bằng `3` cho 3 worker). Ngay khi worker nào vừa chấm xong và `BasicAck`, worker đó lập tức nhận bài kế tiếp, tạo ra tỷ lệ chia tải tối ưu `3 / 4 / 3` và rút ngắn tổng thời gian từ `20s` xuống đúng `⌈10 / 3⌉ × 2s = 8s`.

### 5.3. BT3 — Tắt đột ngột Worker giữa chừng khi chưa `BasicAck` (`GRADING_DELAY_SECONDS=10`)
Thực nghiệm gửi bài nộp `1011` (`priority = 2`) khi `W1` đặt `GRADING_DELAY_SECONDS = 10`, sau đó buộc dừng tiến trình `W1` ở giây thứ 2 trước khi kịp gọi `BasicAckAsync`, rồi bật `W2` (`GRADING_DELAY_SECONDS = 2`):

| Giai đoạn quan sát | `Ready` | `Unacked` | `Consumers` | Diễn biến trên Broker & Worker |
| :--- | :---: | :---: | :---: | :--- |
| **1. `W1` đang chấm ở giây thứ 2** | `0` | **`1`** | `1` | `W1` đã nhận `#1011` nhưng chưa gọi `BasicAck`; RabbitMQ giữ bản sao ở vùng `Unacked`. |
| **2. Ngay sau khi tắt đột ngột `W1`** | **`1`** | `0` | `0` | Kênh TCP của `W1` đóng mà chưa `BasicAck`; RabbitMQ tự động thu hồi `#1011` từ `Unacked` trả về `Ready` kèm cờ `Redelivered = true`. |
| **3. Bật `W2` chấm xong sau 2s** | `0` | `0` | `1` | `W2` nhận ngay `submission 1011 [GIAO LAI]`, chấm được `score = 10`, gọi `BasicAck` -> tin được xóa an toàn. |

### 5.4. BT4 — Thêm `Notification.Worker` nghe cùng hàng đợi `edusubmit.grading.jobs`
- **Hiện tượng thực tế khi chạy thử (gửi 4 bài `1012..1015`):**
  - `Grading.Worker (W1)` chỉ nhận được **1 bài** (`1013`) vì mỗi bài phải chấm mất 2 giây.
  - `Notification.Worker (Notif)` chỉ ghi nhật ký tức thời rồi gọi `BasicAck` ngay nên đã **cướp mất 3/4 bài nộp** (`1012`, `1014`, `1015`) và xóa chúng khỏi hàng đợi! Ba bài nộp này **vĩnh viễn không bao giờ được chấm điểm**.
- **Nguyên nhân gốc rễ:** Một hàng đợi (`Queue`) trong RabbitMQ thực hiện **chia tải cạnh tranh (Competing Consumers)** giữa các consumer chứ **không phát quảng bá (broadcast)** một thông điệp cho nhiều dịch vụ khác chức năng. Khi `Notification.Worker` gọi `BasicAck`, RabbitMQ hiểu là công việc đã hoàn thành và xóa luôn thông điệp.
- **Đề xuất kiến trúc khắc phục đúng chuẩn RabbitMQ (`Fanout Exchange`):**
  - `Submission.Api` không publish thẳng vào một queue đơn lẻ (`exchange: ""`), mà publish sự kiện `SubmissionReceived` vào một **`Fanout Exchange`** tên là `edusubmit.submissions.fanout`.
  - Tạo **2 hàng đợi độc lập** cùng bind vào exchange này:
    1. `edusubmit.grading.jobs` → chỉ dành cho dàn `Grading.Worker` cạnh tranh nhau chấm điểm.
    2. `edusubmit.notifications.jobs` → chỉ dành cho `Notification.Worker` gửi thông báo / ghi nhật ký.
  - Khi có 1 bài nộp mới, `Fanout Exchange` nhân bản thông điệp sang cả hai hàng đợi: bài nộp vừa chắc chắn được chấm điểm, vừa được ghi thông báo độc lập mà không bao giờ tranh tin của nhau.

---

## 6. Bảng "Phá thử" (Dự đoán vs Kết quả thật)

### 6.1. Phá thử trên `TaskQueueDemo` (6 tình huống)

| Thao tác phá thử | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích cơ chế |
| :--- | :--- | :--- | :--- |
| **1. Tắt mọi `TaskProcessor`, chạy `MessageSender -- 5`** | `MessageSender` vẫn chạy thành công, 5 việc nằm chờ trong RabbitMQ. | `MessageSender` in gửi xong 5 việc trong vài ms, không lỗi; `rabbitmqctl list_queues` báo `Ready = 5, Unacked = 0, Consumers = 0`. | Producer và Consumer tách rời hoàn toàn về thời gian: Producer chỉ giao tiếp với Broker chứ không cần Consumer đang sống. |
| **2. Đổi `TaskProcessor` sang `autoAck: true`, tắt worker khi đang `Task.Delay`** | Việc đang xử lý dở bị mất luôn, không được giao lại cho worker khác. | Ngay khi worker nhận tin, `Unacked = 0` và `Ready` giảm ngay. Tắt worker giữa chừng rồi bật lại không còn tin nào được giao lại. | Với `autoAck: true` (At-most-once), RabbitMQ xóa thông điệp khỏi RAM/đĩa ngay khoảnh khắc đẩy xuống TCP socket của consumer. |
| **3. Khai báo lại `demo.task.queue` với `durable: false`** | RabbitMQ từ chối khai báo do xung đột thuộc tính hàng đợi đã tồn tại. | Văng ngoại lệ `OperationInterruptedException: AMQP close-reason, code=406, text='PRECONDITION_FAILED - inequivalent arg 'durable' for queue 'demo.task.queue': received 'false' but current is 'true''`. | Trong AMQP 0-9-1, `QueueDeclare` chỉ idempotent khi mọi tham số cốt lõi (`durable`, `exclusive`, `autoDelete`, `arguments`) khớp hoàn toàn với hàng đợi hiện có. |
| **4. Đặt `PrefetchCount = 10` trên 2 worker rồi gửi 6 việc** | Worker đầu tiên ôm hết cả 6 việc, worker thứ hai ngồi không. | `W1` nhận dồn cả 6 thông điệp (`Unacked = 6`), tốn 12 giây xử lý tuần tự; `W2` không nhận được việc nào. | `prefetchCount = 10` cho phép RabbitMQ đẩy trước tối đa 10 tin chưa `Ack` cho một consumer, nên 6 tin chưa chạm ngưỡng để chuyển sang consumer kế tiếp. |
| **5. Sửa tên hàng đợi ở Worker thành `"demo.tasks"` (lệch với `"demo.task.queue"`)** | Không báo lỗi biên dịch hay lỗi kết nối, nhưng worker chờ mãi không nhận được việc. | RabbitMQ tạo thêm hàng đợi rỗng `demo.tasks` (`Ready = 0, Consumers = 1`), trong khi `demo.task.queue` giữ nguyên `Ready = 2, Consumers = 0`. | `QueueDeclareAsync` tự tạo hàng đợi mới nếu tên chưa tồn tại. Đưa hằng số tên hàng đợi vào `Messaging.Contracts` giúp triệt tiêu lỗi gõ lệch chuỗi này. |
| **6. Gửi tin JSON hỏng `{ day-khong-phai-json` khi sửa nhánh lỗi thành `requeue: true`** | Tin hỏng bị trả lại hàng đợi và giao lại liên tục không dừng. | Log cảnh báo chạy cuộn liên tục hàng nghìn dòng/giây với cùng một chuỗi `{ day-khong-phai-json`, CPU tăng vọt cho tới khi đổi lại `requeue: false`. | `BasicNack(requeue: true)` đặt lại tin hỏng vào đầu hàng đợi. Vì lỗi cú pháp JSON là lỗi vĩnh viễn (không tự khỏi khi thử lại), bắt buộc phải `requeue: false` (hoặc đẩy sang Dead-Letter Queue). |

### 6.2. Bảng Phá thử bắt buộc trên `AsyncQueueSubmissionSystem` (`PT1` – `PT4`, kèm cột Ảnh minh chứng)

| Mã | Thao tác phá thử | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích cơ chế | Ảnh |
| :---: | :--- | :--- | :--- | :--- | :--- |
| **`PT1`** | **`POST /api/submissions` thiếu `answerText`** *(bỏ qua validate qua `X-Skip-Validation: true` để tái hiện lỗi gốc, đồng thời kiểm tra lại khi bật validate mặc định)* | Nếu API không chặn đầu vào thì vẫn trả `202 Accepted`, nhưng `Grading.Worker` sẽ lỗi `NullReferenceException` trước `BasicAck`, để lại `Unacked = 1`. Khi bật validate mặc định, API trả `400 Bad Request`. | API vẫn trả **`202 Accepted`** (`submissionId: 1016`), `Grading.Worker` văng **`NullReferenceException`** tại `job.AnswerText.Trim()` trước dòng `BasicAckAsync`, trên RabbitMQ kẹt **`Ready = 0, Unacked = 1`**, `tong = 0`. *(Khi bật validate mặc định: API chặn ngay `400 Bad Request`).* | Dữ liệu bẩn lọt qua cổng API trở thành "poison message" làm worker văng ngoại lệ trước khi gửi `BasicAck`, khiến tin kẹt ở `Unacked = 1` và tắc luôn worker do `prefetchCount = 1`. Cần validate chặt tại API (`400`) kết hợp `try/catch` + `BasicNack(requeue: false)` ở worker. | ![PT1](anh/PT1.png) |
| **`PT2`** | **Tắt RabbitMQ (`docker stop edusubmit-rabbitmq`) rồi gọi `POST /api/submissions`** | `Submission.Api` không kết nối được TCP `5672` và trả về lỗi `500 Internal Server Error` (`BrokerUnreachableException`). | Nhận **`HTTP 500 InternalServerError`** kèm ngoại lệ **`RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable`**. | Khi broker trung tâm dừng và API không có hàng đợi/Outbox cục bộ, `Submission.Api` không được phép trả `202 Accepted` giả tạo vì sẽ làm thất lạc bài nộp của sinh viên. | ![PT2](anh/PT2.png) |
| **`PT3`** | **Tắt `Grading.Worker (W1)` giữa lúc đang chấm (`GRADING_DELAY_SECONDS=10`), sau đó bật worker khác `W2`** | Khi `W1` bị tắt trước khi `BasicAck`, RabbitMQ chuyển tin từ `Unacked = 1` về `Ready = 1`; khi bật `W2`, `W2` nhận tin với cờ `[GIAO LAI]` và chấm xong (`Ready = 0, Unacked = 0`). | **Trước (`PT3a`):** `W1` đang chấm `#1011` (`Ready = 0, Unacked = 1`) -> tắt đột ngột `W1` -> RabbitMQ lập tức thu hồi về **`Ready = 1, Unacked = 0`**.<br>**Sau (`PT3b`):** Bật `W2` -> in **`Nhan submission 1011 ... [GIAO LAI]`**, chấm xong `score = 10` và `BasicAck` -> **`Ready = 0, Unacked = 0`**. | Cơ chế xác nhận thủ công (`autoAck: false`) bảo đảm tính bền vững *At-least-once*: RabbitMQ chỉ xóa tin khi nhận `BasicAck`; nếu kết nối TCP của consumer đứt giữa chừng, broker tự động trả tin về `Ready` với cờ `Redelivered = true`. | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **`PT4`** | **Tắt toàn bộ `Grading.Worker`, nộp 3 bài (`1001..1003`), sau đó bật lại `Grading.Worker`** | Khi tắt worker, 3 bài vẫn nhận `202 Accepted` và nằm chờ ở `Ready = 3, Unacked = 0`. Khi bật lại worker, 3 bài được chấm lần lượt và `Ready` giảm từ `3` về `0`. | **Trước (`PT4a`):** Không có consumer, gửi 3 `POST` đều nhận **`202 Accepted`** (`~105 ms`), RabbitMQ hiển thị **`Ready = 3, Unacked = 0, Consumers = 0`**.<br>**Sau (`PT4b`):** Bật lại `W1` -> lần lượt in `Da cham submission 1001`, `1002`, `1003` -> RabbitMQ về **`Ready = 0, Unacked = 0`**. | Chứng minh tính **tách rời thời gian (temporal decoupling)** và chịu lỗi của hàng đợi bền vững (`durable: true`, `Persistent: true`): tầng tiếp nhận HTTP vẫn hoạt động bình thường khi tầng worker tạm dừng bảo trì. | ![PT4a](anh/PT4a.png)<br>![PT4b](anh/PT4b.png) |

*(Ngoài 4 ca `PT1`–`PT4` bắt buộc trên, `requests.http` còn kiểm thử thêm: `priority = 9` -> `400 Bad Request`, JSON hỏng `{ abc` -> `400 Bad Request`, `GET /api/submissions/9999` -> `404 Not Found`.)*

---

## 7. Câu hỏi thảo luận & Tổng kết so sánh 3 phong cách giao tiếp

### 7.1. Làm sao cập nhật trạng thái từ `Processing` sang `Graded` kèm điểm số? (So sánh 2 cách — Slide 63)
1. **Cách 1 — `Grading.Worker` gọi ngược `PUT /internal/submissions/{id}/grade` về `Submission.Api`:**
   - *Ưu điểm:* Dễ cài đặt, luồng dữ liệu trực quan, không cần tạo thêm hàng đợi hay consumer trên `Submission.Api`.
   - *Nhược điểm:* Tạo sự phụ thuộc ngược (reverse coupling): nếu `Submission.Api` đang khởi động lại đúng lúc Worker chấm xong thì lời gọi `PUT` thất bại (phải tự viết logic retry), và khi mở rộng nhiều bản sao `Submission.Api` thì không thể dùng RAM (`SubmissionStore` cục bộ) mà bắt buộc phải lưu chung vào CSDL.
2. **Cách 2 — `Grading.Worker` phát sự kiện `GradingCompletedEvent` lên Exchange `edusubmit.grading.completed` (`Fanout` / `Topic`):**
   - *Ưu điểm:* Tách rời hoàn toàn 2 chiều (100% event-driven). `Submission.Api` (hoặc dịch vụ lưu trữ), `DashboardService` (đẩy điểm thời gian thực qua SignalR Bài 3) và `EmailNotificationService` đều có thể cùng đăng ký nhận sự kiện chấm xong mà `Grading.Worker` không cần sửa một dòng code nào. Nếu `Submission.Api` tạm tắt, kết quả điểm vẫn nằm an toàn trong hàng đợi kết quả chờ cập nhật sau.
   - *Nhược điểm:* Kiến trúc nhiều hàng đợi hơn, cần xử lý tính lũy đẳng (**Idempotency** — nhận trùng sự kiện cập nhật điểm 2 lần vẫn ra cùng kết quả).

### 7.2. Chiến lược xử lý khi hàng nghìn bài nộp dồn vào 5 phút cuối trước giờ khóa sổ (`Ready` tăng lên hàng nghìn — Slide 64)
1. **Tăng quy mô ngang dàn Worker (Horizontal Auto-scaling):** Nhờ `BasicQos(prefetchCount: 1)` và thiết kế không trạng thái (stateless), có thể tăng nhanh số container `Grading.Worker` từ 2 lên 20–50 bản sao dựa theo ngưỡng độ dài hàng đợi (`Ready > 100`, ví dụ qua Kubernetes KEDA) để tốc độ rút hàng đợi tăng tuyến tính.
2. **Phân luồng ưu tiên / Tách hàng đợi nhanh – chậm:** Tách bài trắc nghiệm chấm nhanh (<50ms) sang hàng đợi riêng và bài tự luận/chạy test code nặng (2–10s) sang hàng đợi riêng để bài ngắn không bị chặn sau bài nặng (tránh Head-of-Line Blocking).
3. **Tái sử dụng kết nối RabbitMQ (`IConnection` Singleton + Channel Pool) tại `Submission.Api`:** Tránh tạo mới kết nối TCP cho mỗi request khi có hàng nghìn lượt nộp/giây.
4. **Giới hạn kích thước hàng đợi & Backpressure (`x-max-length` + Dead-Letter / Outbox):** Cấu hình giới hạn an toàn cho RAM/đĩa của RabbitMQ, kết hợp hiển thị thời gian chờ ước tính trên giao diện sinh viên (thông báo rõ *"Đã ghi nhận thời điểm nộp đúng hạn lúc 23:58:12, bài đang xếp thứ #420 chờ chấm"* để sinh viên yên tâm không bấm F5 nộp lặp lại).

### 7.3. Bảng so sánh REST nội bộ vs gRPC (Bài 5) vs Hàng đợi RabbitMQ (Bài 6)

| Tiêu chí | REST nội bộ (HTTP/JSON) | gRPC nội bộ (HTTP/2 + Protobuf — Bài 5) | Hàng đợi RabbitMQ (AMQP — Bài 6) |
| :--- | :--- | :--- | :--- |
| **1. Kiểu giao tiếp** | Đồng bộ (Request / Response trực tiếp). | Đồng bộ hoặc Streaming tốc độ cao trực tiếp. | **Bất đồng bộ** qua trung gian Message Broker. |
| **2. Bên gọi có chờ kết quả ngay?** | **Có** — chặn cho tới khi bên nhận xử lý xong. | **Có** — chặn cho tới khi RPC hoàn tất (rất nhanh nếu tác vụ nhẹ). | **Không** — chỉ chờ Broker nhận tin (~vài ms), trả ngay `202 Accepted`. |
| **3. Khi dịch vụ đích tạm tắt 30 giây** | Lỗi ngay (`500`/`502`/`503`), phải tự retry ở client. | Lỗi ngay (`RpcException: Unavailable`), phải tự retry. | **Không mất việc** — thông điệp nằm bền vững (`Ready`) trong Broker chờ dịch vụ đích bật lại. |
| **4. Chịu tải đột biến (giờ khóa sổ)** | Kém — dễ nghẽn dây chuyền (cascading failure) và timeout. | Tốt hơn REST về băng thông nhưng vẫn nghẽn nếu tác vụ đích chạy lâu (2s/bài). | **Rất xuất sắc** — hàng đợi đóng vai trò bộ đệm giảm chấn (shock absorber / load leveling). |
| **5. Độ phức tạp vận hành** | Thấp nhất — không cần hạ tầng trung gian, dễ debug bằng `requests.http`. | Trung bình — cần quản lý file `.proto`, HTTP/2, công cụ test chuyên biệt. | Cao hơn — phải vận hành thêm cụm RabbitMQ, giám sát `Ready`/`Unacked`, xử lý Idempotency & Dead-Letter Queue. |
| **6. Khi nào chọn trong EduSubmit?** | Cổng API công khai cho trình duyệt/mobile (`GET`, `POST` bên ngoài). | Truy vấn nội bộ cần **kết quả tức thời**, tần suất cao, độ trễ thấp (kiểm tra quyền thi, lấy đề/rubric). | Tác vụ **nặng, tốn thời gian hoặc cần phát sự kiện** (chấm code/tự luận nền, gửi email, xuất báo cáo). |
