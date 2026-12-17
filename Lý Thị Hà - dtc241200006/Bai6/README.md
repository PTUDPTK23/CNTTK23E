# Bài 6 – Xử lý bất đồng bộ với Hàng đợi và Worker Service (RabbitMQ)

- **Sinh viên:** Lý Thị Hà
- **MSSV:** `dtc241200006`
- **Học phần:** Phát triển ứng dụng phân tán (ICTU – TS. Dương Thu Mây)
- **Công nghệ:** .NET 10, ASP.NET Core Minimal API, .NET Worker Service, `RabbitMQ.Client` v7.2.2, Docker (`rabbitmq:3-management`)

---

## 1. Cấu trúc thư mục `Bai6`

```text
Bai6/
├── README.md                                  # Báo cáo giải thích, sơ đồ, bảng phá thử có ảnh, BT1–BT4, ôn tập & thảo luận
├── anh/                                       # Ảnh minh chứng chấm điểm (≤ 1 MB, có thao tác + kết quả + đường dẫn MSSV + commit ngắn)
│   ├── CD1.png                                # Chạy đúng 1: Terminal Submission.Api + Grading.Worker + 202 Accepted
│   ├── CD2.png                                # Chạy đúng 2: Trang quản trị RabbitMQ 15672 (tab Queues: Ready, Unacked)
│   ├── PT1.png                                # Phá thử 1: Gửi thiếu answerText
│   ├── PT2.png                                # Phá thử 2: Tắt RabbitMQ rồi POST (500 BrokerUnreachableException)
│   ├── PT3a.png / PT3b.png                    # Phá thử 3: Tắt Worker giữa lúc chấm (Unacked 1 -> Ready 1, Worker khác in GIAO LAI)
│   └── PT4a.png / PT4b.png                    # Phá thử 4: Tắt Worker, nộp 3 bài (Ready 3), bật lại Worker (Ready 3 -> 0)
├── TaskQueueDemo/                             # Phần 2: Demo hàng đợi cơ bản + Luyện tập PI 6.2
│   ├── .gitignore
│   ├── TaskQueueDemo.slnx
│   └── src/
│       ├── Messaging.Contracts/               # QueueNames.TaskQueue ("demo.task.queue"), TaskMessage
│       ├── MessageSender/                     # Producer CLI (gửi N tin, tam-thoi, hong, priority 1..3)
│       └── TaskProcessor/                     # Worker Service (BackgroundService, Prefetch=1, autoAck:false, 3 nhánh ACK/NACK)
└── AsyncQueueSubmissionSystem/                # Phần 3: Hệ thống EduSubmit chấm bài bất đồng bộ + BT1–BT4
    ├── .gitignore
    ├── AsyncQueueSubmissionSystem.slnx
    ├── requests.http                          # 12 ca kiểm thử HTTP (REST Client cổng 5000)
    └── src/
        ├── EduSubmit.Contracts/               # MessagingNames.GradingQueue ("edusubmit.grading.jobs"), DTO & Priority
        ├── Submission.Api/                    # Minimal API cổng 5000 (202 Accepted, validate, sync-demo, callback PUT)
        ├── Grading.Worker/                    # Worker chấm điểm (autoAck:false, Prefetch=1, callback tùy chọn)
        └── Notification.Worker/               # Worker minh họa BT4 (vì sao không dùng chung 1 hàng đợi)
```

---

## 2. Hướng dẫn khởi chạy và kiểm thử

### Bước 1: Khởi động RabbitMQ bằng Docker

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

- Cổng AMQP cho ứng dụng .NET: `localhost:5672`
- Trang quản trị RabbitMQ Management UI: `http://localhost:15672` (tài khoản mặc định: `guest` / `guest`)

### Bước 2: Chạy Phần 2 – `TaskQueueDemo`

Mở 2 cửa sổ PowerShell tại `Bai6/TaskQueueDemo`:

```powershell
# Cửa sổ 1 – Chạy Worker Service (W1)
dotnet run --project src/TaskProcessor

# (Tùy chọn chạy thêm Worker W2 ở cửa sổ khác để quan sát chia việc)
$env:Worker__Name="W2"; dotnet run --project src/TaskProcessor
```

```powershell
# Cửa sổ 2 – Chạy MessageSender gửi tin nhắn
dotnet run --project src/MessageSender -- 5              # Gửi 5 việc thường (priority = 1)
dotnet run --project src/MessageSender -- 3 gap 3        # Luyện tập PI 6.2: 3 việc ưu tiên 3 (xử lý 1s thay vì 2s)
dotnet run --project src/MessageSender -- 1 tam-thoi     # Lỗi tạm thời -> NACK (requeue=true) -> giao lại (GIAO LAI) -> ACK
dotnet run --project src/MessageSender -- hong           # JSON hỏng -> NACK (requeue=false) -> bỏ qua, không lặp vô hạn
```

### Bước 3: Chạy Phần 3 – `AsyncQueueSubmissionSystem` (EduSubmit)

Mở 3 cửa sổ PowerShell tại `Bai6/AsyncQueueSubmissionSystem`:

```powershell
# Cửa sổ 1 – Chạy Submission.Api (cổng 5000)
dotnet run --project src/Submission.Api
```

```powershell
# Cửa sổ 2 – Chạy Grading.Worker (W1)
dotnet run --project src/Grading.Worker

# (Tùy chọn: bật callback cập nhật trạng thái Processing -> Graded về Submission.Api)
$env:WORKER_NAME="W1"; $env:API_BASE_URL="http://localhost:5000"; dotnet run --project src/Grading.Worker
```

```powershell
# Cửa sổ 3 – Gửi yêu cầu bằng file requests.http (VS Code REST Client) hoặc PowerShell
Invoke-RestMethod -Uri http://localhost:5000/api/submissions -Method Post -ContentType "application/json" -Body '{"assignmentId":101,"studentId":"dtc241200006","answerText":"Bai nop bat dong bo qua RabbitMQ trong Bai 6.","priority":3}'
```

**Chạy thí nghiệm BT2 (3 Worker chia 10 bài):**
Mở 3 terminal cho `Grading.Worker` với biến môi trường `WORKER_NAME` là `W1`, `W2`, `W3`, sau đó gửi liên tiếp 10 request `POST /api/submissions`.

**Chạy thí nghiệm BT4 (minh họa lỗi dùng chung hàng đợi):**
Chạy song song `src/Grading.Worker` và `src/Notification.Worker` rồi gửi 4 bài nộp.

---

## 3. Trả lời câu hỏi Phần 1 (Đặt vấn đề, Chọn tác vụ & Kiểm tra)

### 3.1. Ba câu hỏi đặt vấn đề đầu giờ (Slide 3 & Slide 67)

1. **Chấm một bài mất 2 giây. Cách Bài 5 (gọi đồng bộ và chờ) và cách Bài 6 (bỏ vào hàng đợi): máy khách nhận phản hồi sau bao nhiêu mili giây?**
   - **Đồng bộ (Bài 5):** khoảng **~2.018 ms** (khách phải giữ kết nối HTTP chờ chấm xong hoàn toàn mới nhận `200 OK`).
   - **Bất đồng bộ qua hàng đợi (Bài 6):** khoảng **~10–30 ms** (`Submission.Api` chỉ đẩy thông điệp vào RabbitMQ rồi trả ngay `202 Accepted`). **Lưu ý:** Hàng đợi **không** làm thuật toán chấm bài chạy nhanh hơn (chấm vẫn mất 2 giây), mà chỉ **dời thời gian chờ** ra khỏi kết nối HTTP sang Worker chạy nền.
2. **Dịch vụ chấm bài tắt 10 phút đúng lúc 300 sinh viên nộp bài trước hạn. Bài nộp đi đâu, có mất không?**
   - Ở **Bài 5 (gRPC đồng bộ):** API báo lỗi `503 Service Unavailable`, 300 sinh viên không nộp được bài.
   - Ở **Bài 6 (RabbitMQ):** API vẫn trả `202 Accepted`; 300 thông điệp nằm an toàn trong hàng đợi `edusubmit.grading.jobs` (nhờ cấu hình `durable: true` + `Persistent = true` ghi xuống đĩa). Sau 10 phút khi `Grading.Worker` bật lại, nó tự động lấy từng bài ra chấm tiếp — **không mất bài nào**.
3. **Chạy 3 tiến trình chấm bài cùng lúc và gửi 10 bài. Mỗi bài được chấm mấy lần, ai chấm bài nào?**
   - Mỗi bài chỉ được giao cho **đúng 1 worker** theo mô hình **Competing Consumers** (các worker chia nhau hàng đợi, ví dụ tỉ lệ `3 / 3 / 4` nhờ `BasicQosAsync(0, 1, false)`). Nếu 1 worker bị sập trước khi gửi `ACK`, RabbitMQ trả bài đó về `Ready` và giao lại cho worker khác (`at-least-once`).

### 3.2. Việc nào của EduSubmit nên đưa vào hàng đợi? (Slide 10–11)

| Tác vụ | Mất nhiều thời gian? | Bên xử lý có thể tạm tắt? | Cần hấp thụ tải đột biến? | Cần kết quả NGAY? | Quyết định |
| :--- | :---: | :---: | :---: | :---: | :--- |
| **A. Xem danh sách bài tập** | Không | Không | Không | **Có** | **REST / GraphQL** |
| **B. Chấm bài tự động** (2s – 2 phút) | **Có** | **Có** | **Có** (23:59) | Không | **Đưa vào Hàng đợi** |
| **C. Gửi email thông báo điểm cho 300 SV** | **Có** | **Có** (mail server) | **Có** | Không | **Đưa vào Hàng đợi** |
| **D. Đăng nhập** (kiểm tra mật khẩu, cấp token) | Không | Không | Không | **Có** | **REST** |

> **Kết luận:** Chọn **B và C** vào hàng đợi. Không dùng hàng đợi cho mọi thứ: tác vụ người dùng cần kết quả ngay để tiếp tục thao tác phải dùng REST/GraphQL/gRPC.

### 3.3. Bốn câu hỏi Kiểm tra chốt Phần 1 (Slide 24–25)

1. **API trả 202 sau 10 ms. Việc chấm bài có nhanh hơn không?**
   → **Không.** Thời gian chấm vẫn là 2 giây; hàng đợi chỉ tách thời gian phản hồi HTTP khỏi thời gian xử lý nặng của Worker.
2. **Tắt `Grading.Worker` rồi gửi 3 bài. API trả mã gì? Trang quản trị hiện gì?**
   → API vẫn trả **`202 Accepted`** cho cả 3 bài. Tab *Queues* trên `http://localhost:15672` hiển thị hàng đợi `edusubmit.grading.jobs` có **`Ready = 3`**, **`Unacked = 0`**.
3. **Worker nhận thông điệp, đang chấm thì bị tắt (chưa ACK). Thông điệp đi đâu?**
   → Ngay khi kết nối TCP của Worker đóng, RabbitMQ đưa thông điệp từ `Unacked` quay lại trạng thái **`Ready`** và giao cho worker khác (hoặc chính worker đó khi bật lại) kèm cờ **`ea.Redelivered = true`**.
4. **Hai worker nghe cùng một hàng đợi. Mỗi bài được mấy worker nhận?**
   → **Chỉ một worker** (mô hình *Competing Consumers*). Nếu muốn tất cả các bên đều nhận bản sao, phải dùng **Fanout Exchange** với mỗi dịch vụ một hàng đợi riêng (Bài 7).

---

## 4. Giải thích kiến trúc, luồng 5 bước & Bài tập BT1–BT4 (Tiêu chí 3)

### 4.1. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?

- **`200 OK`** mang ngữ nghĩa: yêu cầu đã được **xử lý xong hoàn toàn** và thân phản hồi chứa kết quả cuối cùng (ví dụ đã có điểm số).
- **`202 Accepted`** mang ngữ nghĩa chính xác của chuẩn HTTP cho xử lý bất đồng bộ: máy chủ đã **tiếp nhận yêu cầu hợp lệ** và đưa vào hàng đợi để xử lý sau, **chưa có kết quả chấm ngay tại thời điểm phản hồi**.
- Khi trả `202 Accepted`, API đính kèm header `Location: /api/submissions/{id}` và trường `statusUrl` cùng `status: "Processing"` để client biết địa chỉ tra cứu kết quả về sau (`GET /api/submissions/{id}`).

### 4.2. Sơ đồ luồng 5 bước (đồng bộ vs bất đồng bộ)

```mermaid
sequenceDiagram
    autonumber
    participant Client as Client (HTTP / Web)
    participant API as Submission.Api (:5000)
    participant MQ as RabbitMQ (edusubmit.grading.jobs)
    participant Worker as Grading.Worker (W1/W2/W3)

    Note over Client,MQ: PHẦN ĐỒNG BỘ (~10-30 ms)
    Client->>API: 1. POST /api/submissions (JSON bài nộp + priority)
    API->>API: Kiểm tra đầu vào (studentId, answerText, priority 1..3)
    API->>MQ: 2. BasicPublishAsync (JSON byte, durable + persistent)
    API-->>Client: 3. 202 Accepted + Location: /api/submissions/{id} (Status=Processing)

    Note over MQ,Worker: PHẦN BẤT ĐỒNG BỘ (chạy nền, ~2 giây/bài)
    MQ->>Worker: 4. Giao thông điệp (Prefetch=1, autoAck=false -> Unacked=1)
    Worker->>Worker: Chấm bài (~2s, tính điểm 3/6/8/10)
    opt Nếu bật API_BASE_URL (tùy chọn)
        Worker->>API: PUT /api/submissions/{id}/result (score, gradedBy)
    end
    Worker->>MQ: 5. BasicAckAsync(deliveryTag) -> Broker xóa khỏi hàng đợi
```

- **Đồng bộ (Bước 1 → 3):** `Client ↔ Submission.Api ↔ RabbitMQ` (publish). Client chờ rất ngắn (~10–30 ms) rồi giải phóng kết nối ngay.
- **Bất đồng bộ (Bước 4 → 5):** `RabbitMQ → Grading.Worker → ACK`. Diễn ra độc lập theo tốc độ của Worker; kể cả khi Client đã đóng trình duyệt hoặc Worker tạm tắt.

### 4.3. Ý nghĩa `Ready` và `Unacked` trên RabbitMQ Management (`http://localhost:15672`)

- **`Ready`:** Số thông điệp đang **nằm chờ trong hàng đợi**, chưa được giao cho bất kỳ consumer nào.
  - Ví dụ: Khi tắt hết `Grading.Worker` và gửi 3 bài nộp, `Ready = 3`, `Unacked = 0`.
- **`Unacked` (Unacknowledged):** Số thông điệp **đã được broker giao cho Worker**, Worker đang xử lý nhưng **chưa gửi `BasicAckAsync` / `BasicNackAsync`**.
  - Ví dụ: Khi có 1 Worker (`PrefetchCount = 1`) đang chấm bài (mất 2s) và còn 2 bài xếp hàng phía sau, UI hiển thị `Ready = 2`, `Unacked = 1`.
  - Nếu Worker bị ngắt kết nối (Ctrl+C hoặc crash) khi đang ở trạng thái `Unacked`, RabbitMQ lập tức chuyển thông điệp đó từ `Unacked` về lại `Ready` để tránh mất việc.

### 4.4. Bài tập 1 (BT1) – Thêm trường `Priority` (1..3) và kiểm tra `400 Bad Request`

- Trong `EduSubmit.Contracts/Messages.cs`, bổ sung `int Priority = 1` ở **cuối** `SubmitAssignmentRequest` và `GradingJobMessage`:
  - Đặt ở cuối kèm giá trị mặc định `= 1` giúp **tương thích ngược** với các client cũ chỉ gửi 3 trường (`assignmentId`, `studentId`, `answerText`).
- Trong `Submission.Api/Program.cs`, kiểm tra `request.Priority < 1 || request.Priority > 3`: nếu sai trả ngay `400 Bad Request` kèm thông báo `{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}` và **không** đẩy vào hàng đợi.
- Trong `Grading.Worker/Program.cs`, in đầy đủ `priority={job.Priority}` cả lúc nhận và lúc hoàn tất chấm.
- Trong `TaskQueueDemo` (**Luyện tập PI 6.2**), `MessageSender` nhận thêm tham số thứ 3 (`-- 3 gap 3`), còn `QueueWorker` rút thời gian xử lý của việc `Priority >= 3` xuống còn **1 giây** thay vì `DelaySeconds = 2`.

### 4.5. Bài tập 2 (BT2) – 3 Worker (`W1`, `W2`, `W3`) chia 10 bài

Khi bật đồng thời 3 tiến trình `Grading.Worker` (`WORKER_NAME=W1`, `W2`, `W3`) với `BasicQosAsync(0, 1, false)` (mỗi worker giữ tối đa 1 bài chưa ACK) và gửi 10 bài nộp:

| Worker | Vai trò | `PrefetchCount` | Số bài nhận được (tổng 10 bài) | Nhận xét |
| :--- | :--- | :---: | :---: | :--- |
| `W1` | Consumer 1 | `1` | **3 bài** (hoặc 4) | Nhận bài ngay khi rảnh |
| `W2` | Consumer 2 | `1` | **3 bài** | Không bị dồn tải nhờ `prefetch=1` |
| `W3` | Consumer 3 | `1` | **4 bài** (hoặc 3) | Chia đều theo tốc độ hoàn thành |
| **Tổng** | **Competing Consumers** | — | **10 bài (mỗi bài chấm đúng 1 lần)** | Tổng thời gian giảm từ ~20s (1 worker) xuống ~8s (3 worker) |

### 4.6. Bài tập 3 (BT3) – Tắt Worker giữa chừng trước khi ACK

- Cấu hình `GRADING_DELAY_SECONDS=6` cho `W1` và `W2`, gửi 2 bài nộp.
- Ngay khi `W1` in dòng `Nhan submission #1001 ... dang cham (6s)...`, bấm `Ctrl+C` tắt `W1` trước khi hết 6 giây.
- **Kết quả:** Vì `W1` dùng `autoAck: false` và chưa gọi `BasicAckAsync`, RabbitMQ phát hiện kênh TCP của `W1` đóng → lập tức đưa `#1001` từ `Unacked` về `Ready` → giao lại cho `W2` kèm cờ `ea.Redelivered = true` (`(GIAO LAI)`).
- **Bài học:** Bảo đảm **at-least-once delivery** (không mất bài), nhưng nếu worker chết *sau khi ghi điểm vào DB mà trước khi kịp gửi ACK*, bài sẽ bị chấm lần 2 → logic chấm/lưu điểm cần thiết kế **idempotent** (chấm lại cùng `submissionId` vẫn cho kết quả nhất quán, không tạo bản ghi trùng).

### 4.7. Bài tập 4 (BT4) – Vì sao không được gắn `Notification.Worker` vào chung hàng đợi `edusubmit.grading.jobs`?

- **Hiện tượng khi dùng chung 1 hàng đợi (đã cài đặt demo trong `src/Notification.Worker`):**
  RabbitMQ phân phối tin nhắn từ một hàng đợi theo kiểu **chia nhau (Competing Consumers)** — mỗi thông điệp chỉ giao cho **1 consumer duy nhất**. Khi gửi 4 bài nộp lúc cả `Grading.Worker` và `Notification.Worker` đều nghe `edusubmit.grading.jobs`:
  - `Notification.Worker` lấy mất khoảng 2–3 bài để in thông báo rồi gửi `ACK` → broker **xóa** các tin nhắn đó khỏi hàng đợi.
  - `Grading.Worker` **không bao giờ nhận được** các bài bị lấy mất đó → những bài nộp này mãi mãi kẹt ở trạng thái `Processing` và sinh viên không bao giờ có điểm!
- **Giải pháp đúng (Kiến trúc Pub/Sub – Bài 7):**
  Thay vì gửi trực tiếp vào 1 queue qua default exchange, `Submission.Api` phát thông điệp vào một **Fanout Exchange** (ví dụ `edusubmit.submissions.fanout`). Exchange nhân bản thông điệp gửi đồng thời sang **2 hàng đợi độc lập**:
  1. `edusubmit.grading.jobs` → chỉ `Grading.Worker` (có thể scale nhiều bản sao) đọc để chấm điểm.
  2. `edusubmit.notification.jobs` → chỉ `Notification.Worker` đọc để gửi email/thông báo.

---

## 5. Thí nghiệm Phá thử (Tiêu chí 4 – Bảng 4 cột)

### 5.1. Phá thử `TaskQueueDemo` (Slide 42)

| Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Đặt `autoAck: true`, tắt worker khi đang xử lý | Tin nhắn bị mất vì broker đã xóa trước khi xử lý xong | Thông điệp **MẤT** (gửi 3 chỉ xử lý xong 2, mất 1 tin) | Với `autoAck: true`, broker xóa ngay khi vừa đẩy tin qua mạng, không chờ worker xác nhận |
| Quên gọi `BasicAckAsync` trong worker | Tin nhắn bị kẹt ở `Unacked`, worker ngừng nhận tin mới khi đầy `prefetch` | `Unacked` tăng đến bằng `PrefetchCount` rồi đứng yên; tắt worker → tin quay về `Ready` | Broker giữ tin ở `Unacked` chờ ACK; chỉ giải phóng khi consumer đóng kết nối |
| Bên nhận gõ sai tên hàng đợi (ví dụ `demo.task.queues`) | Có thể báo lỗi hoặc không nhận được tin nào | Không báo lỗi; worker chờ mãi; trên `15672` xuất hiện **2 hàng đợi** khác nhau | `QueueDeclareAsync` có tính idempotent và tự **tạo mới** nếu tên chưa tồn tại |
| Khai báo lại `demo.task.queue` với `durable: false` | Broker từ chối do xung đột tham số hàng đợi cũ | Ném lỗi `406 PRECONDITION_FAILED` | Hàng đợi cùng tên bắt buộc phải khai báo trùng khớp mọi thuộc tính (`durable`, `exclusive`, `autoDelete`) |
| `docker restart` broker khi đang có tin chờ | Tin `Persistent = true` trên hàng đợi `durable` còn; tin không bền mất | Tin `Persistent = true` **còn nguyên**; tin không đặt `Persistent` bị **mất** | Chỉ thông điệp bền nằm trong hàng đợi bền mới được RabbitMQ ghi xuống đĩa |
| Tắt RabbitMQ rồi chạy `MessageSender` | Không kết nối được cổng 5672 và ném ngoại lệ | Ném `BrokerUnreachableException` | Producer phụ thuộc broker đang chạy mới có thể publish tin nhắn |

### 5.2. Bảng Phá thử bắt buộc `AsyncQueueSubmissionSystem` – EduSubmit (PT1–PT4 có ảnh minh chứng)

> Mọi ảnh trong thư mục `Bai6/anh/` đều được chụp toàn cửa sổ (`Win + Shift + S`), kích thước ≤ 1 MB, thể hiện rõ: **thao tác + kết quả + đường dẫn thư mục chứa MSSV `dtc241200006` + mã commit ngắn (`git rev-parse --short HEAD`)**.

| Ca | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật (khớp ảnh) | Giải thích | Ảnh minh chứng |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **PT1** | Gửi `POST /api/submissions` **thiếu `answerText`** (Ca 8 trong `requests.http`) | Bản gốc không validate sẽ trả `202` làm worker lỗi kẹt `Unacked = 1`; bản đã thêm validate ở `Submission.Api` sẽ chặn ngay với `400 Bad Request` | API trả **`400 Bad Request`** với JSON `{"error":"answerText khong duoc de trong."}`, không đẩy thông điệp rác vào hàng đợi RabbitMQ | Kiểm tra `string.IsNullOrWhiteSpace(request.AnswerText)` ngay tại cửa vào `Submission.Api` ngăn dữ liệu hỏng làm lỗi worker và kẹt `Unacked = 1` (đồng thời `Grading.Worker` cũng có nhánh `BasicNackAsync(..., requeue: false)` phòng hờ) | ![PT1](anh/PT1.png) |
| **PT2** | Tắt RabbitMQ (`docker stop edusubmit-rabbitmq`) rồi gửi `POST /api/submissions` (Ca 12) | API không kết nối được cổng `5672` của broker và báo lỗi `500` | API trả **`500 Internal Server Error`** kèm ngoại lệ `RabbitMQ.Client.Exceptions.BrokerUnreachableException` (`Connection failed, host 127.0.0.1:5672`) | Sự phụ thuộc ở bước nhận bài chuyển từ dịch vụ chấm bài (Bài 5) sang broker RabbitMQ; do chỉ lưu `SubmissionStore` sau khi publish thành công nên không sinh bản ghi `Processing` ảo | ![PT2](anh/PT2.png) |
| **PT3** | Chạy `Grading.Worker` (`W1`) với delay chậm (`GRADING_DELAY_SECONDS=30`), nộp bài để thấy `Unacked = 1`, sau đó bấm `Ctrl+C` tắt `W1` giữa lúc đang chấm rồi bật worker khác (`W2`) | Khi `W1` tắt trước lúc gọi `BasicAckAsync`, RabbitMQ trả thông điệp từ `Unacked` về `Ready = 1` và giao lại cho `W2` kèm cờ `(GIAO LAI)` | **Trước khi tắt `W1` (`PT3a`):** `edusubmit.grading.jobs` có `Unacked = 1`, `W1` đang chấm chưa ACK.<br>**Sau khi tắt `W1` và bật `W2` (`PT3b`):** tin quay về `Ready = 1` rồi `W2` nhận lại với log **`(GIAO LAI)`**, chấm xong và gửi `ACK` | Nhờ cấu hình `autoAck: false`, broker không xóa tin sớm; khi kết nối TCP của `W1` đóng đột ngột, RabbitMQ tự động giao lại (*at-least-once delivery*) để không mất bài của sinh viên | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **PT4** | Tắt hết `Grading.Worker`, gửi 3 bài nộp hợp lệ (`Ca 2, 3, 4`), kiểm tra tab Queues trên `15672`, sau đó bật lại `Grading.Worker` | Khi worker tắt, API vẫn trả `202` và `Ready = 3`; khi bật worker lại, worker lấy hết 3 bài ra chấm và `Ready` giảm từ `3` về `0` | **Khi tắt Worker (`PT4a`):** API vẫn trả `202 Accepted` cho cả 3 bài; tab Queues hiện `edusubmit.grading.jobs` có **`Ready = 3, Unacked = 0`**.<br>**Khi bật lại Worker (`PT4b`):** `Grading.Worker` lần lượt chấm đủ cả 3 bài và gửi `ACK`, hàng đợi về **`Ready = 0, Unacked = 0`** | Hàng đợi bền (`durable: true`) kết hợp thông điệp bền (`Persistent = true`) giúp tách rời thời gian giữa API và Worker: dịch vụ chấm bài tạm tắt không làm gián đoạn việc nộp bài | ![PT4a](anh/PT4a.png)<br>![PT4b](anh/PT4b.png) |

**Các ca phá thử bổ sung đã kiểm chứng thêm:**
- `POST /api/submissions` với `priority = 9` (BT1 – Ca 5) → **`400 Bad Request`** (`{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}`).
- `POST /api/submissions` với JSON hỏng `{ abc` (Ca 10) → **`400 Bad Request`** ngay tại Minimal API, không vào hàng đợi.
- `Notification.Worker` nghe chung `edusubmit.grading.jobs` (BT4) → giành mất một phần tin nhắn khiến các bài đó kẹt `Processing` (cần Fanout Exchange ở Bài 7).
- Đổi sai tên `GradingQueue` ở Worker → Worker chờ mãi, tab Queues trên `15672` xuất hiện 2 hàng đợi khác nhau.

### 5.3. Kết quả kiểm thử tự động thực tế trên máy (đã build & chạy `Submission.Api`)

- `dotnet build TaskQueueDemo.slnx`: **0 Warning(s), 0 Error(s)**.
- `dotnet build AsyncQueueSubmissionSystem.slnx`: **0 Warning(s), 0 Error(s)**.
- Kiểm thử HTTP trực tiếp vào `Submission.Api`:
  - `GET /` → **`200 OK`** (trả thông tin service & danh sách endpoint).
  - `GET /api/submissions/9999` → **`404 Not Found`**.
  - `POST /api/submissions` thiếu `answerText` → **`400 Bad Request`**.
  - `POST /api/submissions` với `priority = 9` → **`400 Bad Request`**.
  - `POST /api/submissions` với JSON hỏng `{ abc` → **`400 Bad Request`**.
  - `POST /api/submissions/sync-demo` → **`200 OK`** sau **2.015 ms** (`elapsedMs: 2008`, `score: 8` — minh họa độ trễ đồng bộ).
  - `POST /api/submissions` hợp lệ khi RabbitMQ chưa bật → **`500 Internal Server Error`** (`RabbitMQ.Client.Exceptions.BrokerUnreachableException: Connection failed, host 127.0.0.1:5672`).

---

## 6. Trả lời câu hỏi Ôn tập & Thảo luận (Slide 63, 64, 68)

### 6.1. Câu hỏi Ôn tập

- **Câu 1 – Định nghĩa MEP hàng đợi và so sánh với RPC:**
  - *Message Queue MEP (Hàng đợi thông điệp)* là mẫu trao đổi thông điệp bất đồng bộ một chiều (fire-and-forget / point-to-point qua trung gian broker): bên gửi (Producer) đặt thông điệp vào hàng đợi rồi tiếp tục công việc ngay, bên nhận (Consumer/Worker) lấy ra xử lý sau theo nhịp của mình.
  - *So sánh với RPC (như gRPC):* RPC ghép chặt theo thời gian (hai bên phải cùng sống, bên gọi bị chặn chờ kết quả trả về); Hàng đợi tách rời theo thời gian và không gian (hai bên không cần chạy đồng thời, không cần biết địa chỉ IP/cổng của nhau, chỉ cần chung tên hàng đợi và định dạng thông điệp).
- **Câu 4 – Ba hạn chế của giao tiếp đồng bộ và cách hàng đợi khắc phục:**
  1. **Độ trễ nối chuỗi (cascading latency):** Client phải chờ tác vụ nặng (2s–2 phút) → *Hàng đợi* trả `202 Accepted` trong ~10 ms và đẩy việc nặng cho Worker chạy nền.
  2. **Lỗi lan truyền khi dịch vụ đích tắt (temporal coupling):** Dịch vụ chấm bài tắt → API lỗi `503` → *Hàng đợi* lưu giữ thông điệp bền (`durable` + `persistent`), chờ dịch vụ đích bật lại để xử lý tiếp.
  3. **Sập hệ thống khi tải đột biến (traffic spike lúc 23:59):** 300–3.000 request dồn cùng lúc làm tràn luồng/DB của dịch vụ chấm → *Hàng đợi* đóng vai trò bộ đệm hấp thụ tải (load leveling), còn Worker tự rút bài theo năng lực (`prefetch=1`) và dễ dàng mở rộng ngang.
- **Câu 6 – Competing Consumers và điều gì xảy ra khi Worker sập giữa chừng?**
  - *Competing Consumers:* nhiều bản sao của cùng một Worker cùng lắng nghe 1 hàng đợi; RabbitMQ chia mỗi thông điệp cho đúng 1 Worker đang rảnh (kết hợp `BasicQosAsync(0, 1, false)` để chia đều).
  - *Khi 1 Worker sập giữa chừng:* với `autoAck: false`, thông điệp đang làm dở chưa được ACK sẽ tự động chuyển từ `Unacked` về lại `Ready` ngay khi kết nối TCP đứt, sau đó broker giao lại cho Worker khác kèm cờ `Redelivered = true`.
- **Câu 8 – Vai trò của ACK, `autoAck: false`, và phân biệt *at-least-once* vs *exactly-once*:**
  - `ACK` (`BasicAckAsync`) là tín hiệu Worker báo cho RabbitMQ "đã xử lý xong, hãy xóa thông điệp khỏi hàng đợi".
  - Phải đặt `autoAck: false` để broker **không** xóa sớm khi vừa truyền qua mạng; nếu crash giữa chừng thì không mất dữ liệu.
  - *At-least-once (ít nhất một lần):* đảm bảo không mất tin nhắn, nhưng có thể giao trùng (nếu Worker xử lý xong mà sập ngay trước lúc gửi ACK) → đây là cơ chế thực tế của RabbitMQ, yêu cầu Consumer xử lý **idempotent**.
  - *Exactly-once (đúng một lần):* mỗi tin chỉ tác động đúng 1 lần duy nhất; trong hệ phân tán thuần túy qua mạng rất tốn kém/khó đạt ở tầng transport, thường được mô phỏng bằng *at-least-once* kết hợp bảng chống trùng (`deduplication / idempotency key`).
- **Câu 9 – Vì sao dùng `202 Accepted` chứ không dùng `200 OK`?**
  - Vì tại thời điểm API phản hồi, bài nộp **chưa được chấm xong** mà mới chỉ được chấp nhận đưa vào hàng đợi xử lý nền. Trả `200 OK` sẽ gây hiểu nhầm rằng kết quả chấm đã hoàn tất; `202 Accepted` kèm `Location` / `statusUrl` thể hiện đúng trạng thái đang xử lý (`Processing`).
- **Câu 10 – Luồng đầy đủ và chỉ rõ phần đồng bộ / bất đồng bộ:**
  - Đã minh họa đầy đủ tại [Mục 4.2 – Sơ đồ luồng 5 bước](#42-sơ-đồ-luồng-5-bước-đồng-bộ-vs-bất-đồng-bộ): Bước 1–3 (`Client → Submission.Api → RabbitMQ → 202`) là **đồng bộ**; Bước 4–5 (`RabbitMQ → Grading.Worker → chấm bài → callback tùy chọn → ACK`) là **bất đồng bộ**.

### 6.2. Câu hỏi Thảo luận

#### Thảo luận 1: Worker báo kết quả bằng gọi API (a) hay phát sự kiện Fanout (b)? (Slide 63)

| Tiêu chí | (a) Worker gọi `PUT /api/submissions/{id}/result` | (b) Worker phát sự kiện `SubmissionGraded` vào Fanout |
| :--- | :--- | :--- |
| **Làm ngay trong Bài 6** | Có (đã hỗ trợ qua biến `API_BASE_URL`) | Học và áp dụng ở **Bài 7** |
| **Worker phải biết** | Địa chỉ URL + endpoint của `Submission.Api` | Chỉ cần biết tên Exchange |
| **API tắt khi báo kết quả** | Gọi HTTP lỗi (cần retry hoặc `nack requeue:true`) | Sự kiện vẫn nằm chờ an toàn trong hàng đợi |
| **Thêm bên quan tâm mới** (vd: gửi email, cập nhật bảng xếp hạng) | Phải sửa code `Grading.Worker` | **Không cần sửa Worker**, chỉ cần bind thêm queue mới |
| **Mức tách rời (decoupling)** | Thấp hơn | **Cao hơn** |

> **Chốt:** Gọi API phù hợp cho MVP nhanh trong Bài 6; trong hệ thống thực tế nhiều dịch vụ cùng quan tâm kết quả chấm, phát sự kiện qua Fanout Exchange là kiến trúc ưu việt hơn.

#### Thảo luận 2: Hàng nghìn bài tồn trước hạn chót (23:59) – chọn giải pháp nào cho hệ thống chấm bài?

- **Thêm Worker (Horizontal Scaling – Ưu tiên số 1):** Tăng nhanh số tiến trình `Grading.Worker` (kết hợp `prefetch=1`) để tăng thông lượng chấm song song mà không làm mất bài nộp nào.
- **Ưu tiên (Priority Queue / tách queue theo mức `priority` 1..3):** Phù hợp khi cần tách nhóm bài thi chính thức/khẩn (`priority=3`) khỏi bài luyện tập thường (`priority=1`), tránh nghẽn bài quan trọng.
- **Giới hạn độ dài hàng đợi (`x-max-length`) / Backpressure (`429 Too Many Requests`):** Chỉ nên dùng như van bảo vệ hạ tầng khi RAM/đĩa broker sắp cạn kiệt; với bài thi trước hạn chót **không được drop (xóa bỏ) bài nộp của sinh viên**, nên kết hợp lưu DB trước (Outbox) + bật tự động mở rộng Worker (autoscale) thay vì từ chối bài nộp.

#### Thảo luận 3: So sánh ba cách giao tiếp nội bộ đã học (Slide 64)

| Tiêu chí | REST nội bộ (Bài 2) | gRPC (Bài 5) | Hàng đợi – RabbitMQ (Bài 6) |
| :--- | :--- | :--- | :--- |
| **Kiểu MEP** | Yêu cầu–phản hồi (HTTP/JSON) | Yêu cầu–phản hồi, streaming (HTTP/2 + Protobuf) | Bất đồng bộ qua hàng đợi (AMQP) |
| **Người gọi chờ?** | Có | Có | **Không** (`202 Accepted`) |
| **Bên nhận tắt** | Lỗi ngay | Lỗi ngay (`Unavailable`) | **Việc nằm chờ** trong hàng đợi |
| **Mở rộng (Scale)** | Cần Load Balancer | Cần Load Balancer | **Thêm Worker là xong** |
| **Mức tách rời** | Thấp | Thấp (chung hợp đồng `.proto`) | **Cao** (chỉ chung tên queue + contract) |
| **Độ phức tạp vận hành** | Thấp | Trung bình | Cao hơn (thêm broker RabbitMQ cần giám sát) |
| **EduSubmit thắng ở** | Client xem bài tập, đăng nhập | API hỏi dịch vụ chấm nhanh đồng bộ | **Chấm bài tự động, gửi email hàng loạt** |

---

## 7. Ảnh minh chứng chạy đúng (`CD1`, `CD2`)

> *(Các ảnh phá thử `PT1`, `PT2`, `PT3a/PT3b`, `PT4a/PT4b` đã được nhúng trực tiếp vào cột **Ảnh minh chứng** tại [Mục 5.2](#52-bảng-phá-thử-bắt-buộc-asyncqueuesubmissionsystem--edusubmit-pt1pt4-có-ảnh-minh-chứng)).*

### 7.1. `CD1.png` – Chạy đúng `Submission.Api` + `Grading.Worker` (và `202 Accepted` + `Da cham`)

![CD1](anh/CD1.png)

### 7.2. `CD2.png` – Trang quản trị RabbitMQ Management (`http://localhost:15672/#/queues`) hiển thị `Ready` & `Unacked`

![CD2](anh/CD2.png)

### 7.3. Ảnh minh chứng bổ sung (Phần 2 – `TaskQueueDemo` & kiểm chứng `RabbitMQ Management`)

- **`TaskQueueDemo` – Slide 35 (`MessageSender -- 5` khi tắt `TaskProcessor` → `demo.task.queue` hiện `Ready = 5`):**

  ![TaskQueueDemo Ready = 5](./Screenshot%202026-12-17%20103830.png)

- **`TaskQueueDemo` – Luyện tập PI 6.2 (`MessageSender -- 3 gap 3` → `TaskProcessor` nhận `(uu tien 3)` xử lý `1s`):**

  ![TaskQueueDemo uu tien 3](./Screenshot%202026-12-17%20104129.png)

- **`TaskQueueDemo` – Đủ 3 nhánh ACK/NACK (`tam-thoi` → `NACK requeue=true` → `(GIAO LAI)` → `ACK`; `-- hong` → `NACK requeue=false`):**

  ![TaskQueueDemo tam-thoi va JSON hong](./Screenshot%202026-12-17%20104254.png)

---

## 8. Gợi ý chia ≥ 8 commit theo bước (Tiêu chí 5)

Khi nộp PR với tiêu đề **`Bai6 - dtc241200006 - Lý Thị Hà`** (nhớ xóa `bin/`, `obj/` trước khi add):

1. `Bai6 - B1: khoi tao solution TaskQueueDemo va Messaging.Contracts`
2. `Bai6 - B2: cai dat MessageSender gui tin nhan, loi tam-thoi, hong va priority`
3. `Bai6 - B3: cai dat TaskProcessor QueueWorker voi prefetch=1, autoAck=false va PI 6.2`
4. `Bai6 - E1: khoi tao solution AsyncQueueSubmissionSystem va EduSubmit.Contracts`
5. `Bai6 - E2: cai dat Submission.Api tra 202 Accepted va RabbitMqPublisher`
6. `Bai6 - E3: bo sung BT1 validate priority 1..3, answerText va endpoint sync-demo`
7. `Bai6 - E4: cai dat Grading.Worker cham diem, ACK sau xu ly va callback tuy chon`
8. `Bai6 - E5: them Notification.Worker minh hoa BT4 va requests.http (12 ca kiem thu)`
9. `Bai6 - E6: hoan thien README, anh minh chung, BT1-BT4, pha thu va on tap`
