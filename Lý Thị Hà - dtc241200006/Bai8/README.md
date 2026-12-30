# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- **Họ và tên:** Lý Thị Hà
- **MSSV:** `dtc241200006`
- **Lớp:** CNTT K23E – Học phần *Phát triển ứng dụng phân tán* (ICTU – TS. Dương Thu Mây)
- **Định danh sinh viên (khớp 100% ở `StudentInfo.cs` và `.env` của cả 2 thư mục):**
  - `StudentInfo.Mssv` = `dtc241200006` · `.env`: `MSSV=dtc241200006`
  - 4 chữ số cuối MSSV: `0006` → `IdBase = 600` → Mã job / mã bài nộp bắt đầu từ **`601, 602, 603, ...`**
  - Tên container `OpsDemo`: `opsdemo-dtc241200006-webapi-1`, `opsdemo-dtc241200006-backendworker-1`
  - Tên container `EduSubmitCompose`: `edusubmit-dtc241200006-rabbitmq-1`, `edusubmit-dtc241200006-submission-api-1`, `edusubmit-dtc241200006-notification-api-1`, `edusubmit-dtc241200006-grading-worker-1`, `edusubmit-dtc241200006-analytics-worker-1` *(BT4)*
  - Node RabbitMQ: `rabbit@rmq-dtc241200006`

---

## 1. Cấu trúc thư mục `Bai8/`

```text
Bai8/
├── .gitignore
├── README.md
├── anh/                                       # Ảnh minh chứng B1..B6, B7 (BT4), PT1a/b, PT2a/b, PT3a/b, PT4
├── OpsDemo/                                   # Phần 2 (PI 8.2): 8 kỹ thuật vận hành trên WebApi + BackendWorker
│   ├── .gitignore
│   ├── .dockerignore
│   ├── .env                                   # MSSV=dtc241200006
│   ├── OpsDemo.slnx
│   ├── compose.yaml                           # name: opsdemo-${MSSV}, depends_on: service_healthy
│   ├── requests.http                          # 18 ca kiểm thử (≥ 12 ca, mỗi ca có # Mong đợi)
│   └── src/
│       ├── Shared/StudentInfo.cs              # Mssv = "dtc241200006" (link chung cho cả 2 project)
│       ├── WebApi/                            # Cấu hình phân lớp DEMO_, /health & /health/ready, timeout+retry, Idempotency-Key, Dockerfile 2 giai đoạn
│       └── BackendWorker/                     # Công tắc lỗi /admin/fault (fail/slow/lose-reply), TaskStore lũy đẳng, BackgroundService, dừng êm SIGTERM, Dockerfile
└── EduSubmitCompose/                          # Phần 3 (PI 8.3) + Phần 5 (BT4 cộng điểm)
    ├── .gitignore
    ├── .dockerignore
    ├── .env                                   # MSSV=dtc241200006
    ├── EventDrivenNotificationSystem.slnx
    ├── compose.yaml                           # RabbitMQ (check_port_connectivity) + 3 dịch vụ .NET + analytics-worker (BT4) + realtime-client (profile client)
    ├── requests.http                          # 9 ca kiểm thử (≥ 8 ca, @id = 601, studentId = dtc241200006)
    ├── docker/
    │   ├── Submission.Api.Dockerfile
    │   ├── Notification.Api.Dockerfile
    │   ├── Grading.Worker.Dockerfile
    │   ├── Submission.RealtimeClient.Dockerfile
    │   └── Analytics.Worker.Dockerfile        # BT4 (cộng điểm)
    └── src/                                   # Mã nguồn Bài 7 + /health & --health ở 2 API + RabbitMq__HostName + args cho RealtimeClient
```

---

## 2. Trả lời 3 câu giải thích bắt buộc (Tiêu chí 3 – 2 điểm)

### Câu 1: Image và Container khác nhau thế nào? Minh họa bằng `docker images` và `docker compose ps` trên máy em

- **Image** là gói đóng gói **tĩnh, chỉ đọc** chứa mã nguồn đã biên dịch (`.dll`), .NET runtime và cấu hình khởi chạy — giống như **lớp (`class`)** trong C#. Sửa mã nguồn C# không tự đổi image mà phải build lại (`docker compose up -d --build`).
- **Container** là một **thực thể đang chạy** (hoặc đã dừng) được tạo ra từ image, có tiến trình riêng (`PID=1`), hệ thống tệp riêng, tên máy (12 ký tự) và IP riêng trong mạng nội bộ — giống như **đối tượng (`new`)** tạo từ lớp. Từ một image có thể tạo nhiều container độc lập.
- **Minh họa thực tế chạy trên máy em (`dtc241200006`):**

```text
> docker images --format "table {{.Repository}}\t{{.Tag}}\t{{.Size}}"
REPOSITORY                           TAG            SIZE
edusubmit/submission-api             bai8           342MB
edusubmit/notification-api           bai8           342MB
edusubmit/realtime-client            bai8           303MB
edusubmit/grading-worker             bai8           302MB
edusubmit/analytics-worker           bai8           302MB
opsdemo-dtc241200006-webapi          latest         343MB
opsdemo-dtc241200006-backendworker   latest         342MB
mcr.microsoft.com/dotnet/sdk         10.0           1.3GB
mcr.microsoft.com/dotnet/aspnet      10.0           342MB
mcr.microsoft.com/dotnet/runtime     10.0           301MB
rabbitmq                             3-management   392MB
```

*(Image đóng gói 2 giai đoạn chỉ nặng ~302–343 MB — nhỏ hơn ~4 lần so với image `sdk:10.0` 1.3 GB vì chỉ mang theo runtime và file `.dll` đã publish.)*

```text
> docker compose ps --format "table {{.Name}}\t{{.Status}}\t{{.Ports}}"
NAME                                        STATUS                    PORTS
edusubmit-dtc241200006-analytics-worker-1   Up 18 seconds
edusubmit-dtc241200006-grading-worker-1     Up 19 seconds
edusubmit-dtc241200006-notification-api-1   Up 18 seconds (healthy)   0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc241200006-rabbitmq-1           Up 31 seconds (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc241200006-submission-api-1     Up 19 seconds (healthy)   0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```

*(Từ 5 image tĩnh trên, `docker compose up -d` tạo 5 container đang chạy: `rabbitmq` lên trước 31s đạt `(healthy)` rồi 4 dịch vụ .NET mới khởi động sau đó ở mốc 18–19s nhờ `depends_on: condition: service_healthy`.)*

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`? Dẫn chứng ảnh PT4

- Trong môi trường Docker, mỗi container có **không gian mạng riêng (network namespace)** nên địa chỉ `localhost` (`127.0.0.1`) bên trong container `grading-worker` luôn trỏ vào **chính container `grading-worker` đó**, nơi không có RabbitMQ lắng nghe cổng `5672`.
- Docker Compose tự tạo một mạng nội bộ (`edusubmit-dtc241200006_default`) kèm máy chủ DNS tích hợp, tự động phân giải **tên service** (`rabbitmq`) thành địa chỉ IP nội bộ của container RabbitMQ. Ký hiệu hai dấu gạch dưới `__` trong `RabbitMq__HostName` là quy ước của .NET để ánh xạ sang khóa cấu hình `RabbitMq:HostName`.
- **Dẫn chứng từ phá thử PT4 (`anh/PT4.png`):** Khi sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker` rồi chạy `docker compose up -d`, container `edusubmit-dtc241200006-grading-worker-1` kết nối nhầm vào `127.0.0.1:5672` của chính nó, ném `BrokerUnreachableException` (`ConnectFailureException: Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`) ngay lần kết nối đầu tiên và thoát với trạng thái **`Exited (139)`**. Ngược lại, ở Bài 7 chạy `dotnet run` trực tiếp trên máy thật Windows thì RabbitMQ publish cổng `5672` ra máy thật nên `localhost:5672` vẫn kết nối được.

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào? Nêu số task và mã job thật trên máy em

- **Dạng lỗi (theo 5 dạng lỗi của Tanenbaum):** Đây là lỗi **bỏ sót khi gửi (*send-omission*)** — Backend (`BackendWorker`) đã nhận yêu cầu `POST /api/tasks`, **đã xử lý và lưu xong task vào `TaskStore`**, nhưng phản hồi trả về bị mất/lỗi (`lose-reply` giả lập trả HTTP `500`).
- **Vì sao sinh trùng ở PT1a (không có `Idempotency-Key`):** `WebApi` không thể phân biệt giữa "Backend chưa nhận được" (*receive-omission*) và "Backend đã làm xong nhưng phản hồi mất" (*send-omission*). Vì `StandardResilienceHandler` tự động thử lại cả `POST`, `WebApi` gửi lại đúng yêu cầu đó → Backend tạo thêm **task thứ 2** cho cùng **1 `jobId`** (`jobId = 601` tạo ra cả `taskNo: 1` và `taskNo: 2`).
- **Cách `Idempotency-Key` sửa ở PT1b:** Máy khách gửi kèm header `Idempotency-Key: dtc241200006-bai-01`; `WebApi` chuyển tiếp header này sang `BackendWorker`. Lần gọi đầu tiên Backend tạo task mới và lưu ánh xạ `key → BackendTaskResult` vào `ConcurrentDictionary`. Khi gặp `lose-reply` và `WebApi` tự động retry, Backend thấy khóa `dtc241200006-bai-01` đã tồn tại nên **không tạo task mới** mà trả lại kết quả cũ (`HTTP 200`, `replay: true`), đạt ngữ nghĩa **lũy đẳng (*idempotent*)** → `exactly-once ≈ at-least-once (retry) + idempotent server`.
- **Số liệu thật chạy trên máy em (`dtc241200006`):**
  - **PT1a (`anh/PT1a.png`):** `jobId = 601`, `key=(khong co)` → `WebApi` thử lại lần 1 sau `389 ms` (HTTP 500) rồi nhận `Backend 201` sau `441 ms` → Ca 16 (`GET /api/tasks`) cho thấy bị tạo trùng **2 task** (`taskNo = 1` và `taskNo = 2`, `count = 2`) cho cùng `"Nop bai khong co khoa"`.
  - **PT1b (`anh/PT1b.png`):** `jobId = 602`, `key=dtc241200006-bai-01` → `WebApi` thử lại lần 1 sau `1346 ms` (HTTP 500) rồi nhận **`Backend 200`** (không phải `201`) sau `1359 ms` → Ca 16 chỉ tăng thêm đúng **1 task** (`count = 3`, không tăng thành 4).

---

## 3. Bảng và giải thích chi tiết 4 tình huống Phá thử bắt buộc (`PT1` – `PT4`)

### 3.1. Bảng tổng hợp 4 tình huống Phá thử (`PT1` – `PT4`)

| Ca | Thao tác phá thử | Dự đoán (trước khi chạy) | Kết quả thật trên máy (`dtc241200006`) | Ảnh minh chứng | Giải thích tóm tắt (chi tiết ở mục 3.2) |
| :--- | :--- | :--- | :--- | :---: | :--- |
| **PT1** | **OpsDemo (`lose-reply`):**<br>- **PT1a:** Ca 12 (bật `lose-reply` 1 lần) → Ca 13 (`POST /api/jobs` **không** có `Idempotency-Key`) → Ca 16 (`GET /api/tasks`).<br>- **PT1b:** Ca 14 (bật lại `lose-reply` 1 lần) → Ca 15 (`POST /api/jobs` **có** `Idempotency-Key: dtc241200006-bai-01`) → Ca 16. | **PT1a:** `WebApi` tự thử lại `POST` sau khi gặp HTTP `500`, nên `BackendWorker` sẽ tạo trùng **2 task** cho cùng 1 `jobId`.<br>**PT1b:** Khi có `Idempotency-Key`, `BackendWorker` phát hiện khóa trùng ở lần thử lại, trả lại kết quả cũ (`200`, `replay: true`) và chỉ tạo **1 task** mới. | **PT1a:** `WebApi` thử lại lần 1 sau `389 ms` (HTTP `500`) rồi nhận `Backend 201` (`job=601`, `key=(khong co)`); Ca 16 trả **`count = 2`** với 2 task trùng (`taskNo: 1`, `taskNo: 2`).<br>**PT1b:** `WebApi` thử lại lần 1 sau `1346 ms` (HTTP `500`) rồi nhận **`Backend 200`** (`job=602`, `key=dtc241200006-bai-01`); Ca 16 chỉ tăng lên **`count = 3`** (không tăng thành 4). | ![PT1a](anh/PT1a.png)<br>![PT1b](anh/PT1b.png) | **Đúng dự đoán.** Thuộc lỗi **bỏ sót khi gửi (*send-omission*)** trong 5 dạng lỗi. `WebApi` retry cả `POST` gây trùng task (`job 601` → 2 task). Gửi **`Idempotency-Key`** giúp `BackendWorker` nhận diện khóa cũ → trả kết quả cũ (`200`), đạt tính **lũy đẳng (*idempotency*)**. |
| **PT2** | **EduSubmit – dừng `grading-worker`:**<br>1. `docker compose stop grading-worker`<br>2. `docker compose run --rm --no-deps realtime-client`<br>3. Gửi Ca 4 thêm 2 lần<br>4. Kiểm tra tab **Queues** (`15672`) → `PT2a`<br>5. `docker compose start grading-worker`, chờ 10s, xem `docker compose logs --tail=20 grading-worker` → `PT2b` | `Submission.Api` vẫn nhận bài (`202`), máy khách chờ hết 15s báo quá giờ, 3 bài nằm chờ trong `edusubmit.grading.jobs` (`Ready = 3, Total = 3`, Consumers = 0). Khi `start` lại, worker chấm đủ 3 bài theo đúng thứ tự vào hàng đợi. | **PT2a:** `edusubmit-dtc241200006-grading-worker-1` `Stopped`; `realtime-client` nộp `#603` nhận `202 Accepted` rồi báo hết `15s`; Ca 4 thêm 2 lần tạo `#604`, `#605` (`202 Accepted`); tab Queues hiện `edusubmit.grading.jobs` có **`Ready = 3, Unacked = 0, Total = 3`**.<br>**PT2b:** Sau `start grading-worker`, log cho thấy chấm sạch đủ 3 bài đúng thứ tự: **`#603` (10đ) → `#604` (8đ) → `#605` (8đ)**. | ![PT2a_1](anh/PT2a_1.png)<br>![PT2a_2](anh/PT2a_2.png)<br>![PT2b](anh/PT2b.png) | **Đúng dự đoán.** Minh họa **lỗi một phần (*partial failure*)**: worker tắt nhưng API, RabbitMQ, Analytics vẫn sống; người dùng vẫn nộp được bài (`202`), chỉ chậm điểm. Không mất bài nhờ **hàng đợi bền (`durable: true`)** + thông điệp bền + `autoAck: false`. Phải truyền `--no-deps` để Compose không tự bật lại worker. |
| **PT3** | **EduSubmit – dừng `rabbitmq`:**<br>1. `docker compose stop rabbitmq` & `docker compose ps -a`<br>2. Gửi Ca 9 (`POST /api/submissions`) rồi Ca 1 (`GET /health`) → `PT3a`<br>3. `docker compose start rabbitmq`, chờ 25s<br>4. Nộp bài mới bằng `docker compose run --rm realtime-client` → `PT3b` | Khi RabbitMQ dừng, Ca 9 lỗi **`500`** nhưng Ca 1 `/health` vẫn **`200 Healthy`** và `docker compose ps -a` vẫn thấy các container .NET `Up`. Sau `start rabbitmq`, các dịch vụ tự kết nối lại và bài nộp mới chấm bình thường. | **PT3a:** `edusubmit-dtc241200006-rabbitmq-1` báo `Exited (0)`, nhưng `submission-api-1` và `notification-api-1` vẫn `Up (healthy)`; Ca 9 (`#606`) trả **`500 Internal Server Error`** (`3760ms`), Ca 1 vẫn trả **`200 OK` `Healthy`** (`4ms`).<br>**PT3b:** Sau `start rabbitmq` 25s, `realtime-client` nộp bài **`#607`** nhận ngay **`SignalR: submission 607 da cham xong, score=10`**. | ![PT3a_1](anh/PT3a_1.png)<br>![PT3a_2](anh/PT3a_2.png)<br>![PT3b](anh/PT3b.png) | **Đúng dự đoán.** RabbitMQ là **phụ thuộc chung**. `/health` chỉ kiểm tra **còn sống (*liveness*)**, không kiểm tra kết nối RabbitMQ (*readiness*). Khi RabbitMQ bật lại, dịch vụ **tự kết nối lại**. Bài nộp `#606` lúc RabbitMQ tắt bị rollback khỏi `SubmissionStore` (`store.Remove(606)`), nên mã kế tiếp nhảy sang `#607`. |
| **PT4** | **EduSubmit – đặt `localhost` cho worker:**<br>1. Sửa tạm `RabbitMq__HostName: localhost` trong khối `grading-worker` của `compose.yaml`<br>2. `docker compose up -d`, chờ 5s<br>3. `docker compose ps -a grading-worker` và `docker compose logs grading-worker` → `PT4`<br>4. **Sửa lại `rabbitmq`**, `docker compose up -d` xác nhận `Up`, rồi `docker compose down` | Container `grading-worker` kết nối nhầm vào `127.0.0.1:5672` của chính nó, văng `BrokerUnreachableException` (`Connection refused`) và thoát sang trạng thái **`Exited`**. | `docker compose ps -a grading-worker` hiện `edusubmit-dtc241200006-grading-worker-1` trạng thái **`Exited (139)`**; log in rõ `BrokerUnreachableException` → `Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Sau khi sửa lại `rabbitmq`, worker chạy `Up` bình thường. | ![PT4](anh/PT4.png) | **Đúng dự đoán.** Trong Docker, **`localhost` là chính container đó**, khác Bài 7 (chạy trên máy thật Windows có map cổng `5672`). Giao tiếp giữa container phải dùng **tên service (`rabbitmq`)** để DNS nội bộ của Compose phân giải. |

---

### 3.2. Giải thích kỹ thuật chi tiết cho từng tình huống Phá thử (`PT1` – `PT4`)

#### 1) Phân tích chi tiết **PT1** — OpsDemo: Backend làm xong nhưng "mất phản hồi" (`lose-reply`)
- **So với dự đoán:** Kết quả thực tế **khớp hoàn toàn** với dự đoán ở cả PT1a (tạo trùng 2 task) và PT1b (không tạo trùng khi có khóa).
- **Dạng lỗi trong 5 dạng lỗi của Tanenbaum** *(crash / omission / timing / response / arbitrary)*:
  - Chế độ `lose-reply` mô phỏng **lỗi bỏ sót khi gửi (*send-omission*)** (một nhánh của *omission failure*): `opsdemo-dtc241200006-backendworker-1` đã nhận yêu cầu `POST /api/tasks`, đã thực thi xong và ghi task mới vào `TaskStore`, nhưng cố tình trả `HTTP 500` để giả lập trường hợp gói tin phản hồi bị mất trên mạng trên đường quay về `WebApi`.
  - *(Đối chiếu: chế độ `fail` trả `503` không làm gì là bỏ sót khi nhận / quá tải; chế độ `slow` trễ 3000 ms là lỗi thời gian – timing failure).*
- **WebApi đã làm gì khi nhận lỗi:**
  - `opsdemo-dtc241200006-webapi-1` dùng `AddStandardResilienceHandler` (`Microsoft.Extensions.Http.Resilience`) với `MaxRetryAttempts = 3`, `BackoffType = Exponential`, `UseJitter = true` và **mặc định tự động thử lại mọi phương thức HTTP, kể cả `POST`**.
  - Do phía gọi (`WebApi`) **không thể phân biệt** được giữa *"Backend chưa nhận yêu cầu"* (*receive-omission*) và *"Backend đã làm xong nhưng phản hồi bị mất"* (*send-omission*), ngay khi nhận `HTTP 500`, `WebApi` tự động chờ backoff rồi gửi lại nguyên vẹn yêu cầu `POST /api/tasks` (log `Thu lai lan 1 sau 389 ms. Ly do: HTTP 500` ở PT1a và `Thu lai lan 1 sau 1346 ms. Ly do: HTTP 500` ở PT1b).
- **Số task của từng job (số liệu thật trên máy `dtc241200006`):**
  - **PT1a (`anh/PT1a.png`):** Gửi Ca 13 không có khóa (`key=(khong co)`, `jobId = 601`, `"Nop bai khong co khoa"`). Lần gửi 1 tạo `taskNo = 1` nhưng bị `lose-reply` trả `500`; lần thử lại 1 tạo thêm **`taskNo = 2`** và trả `Backend 201` sau `441 ms`. Kiểm tra Ca 16 (`GET /api/tasks`) thấy **`count = 2`** — tức **1 job (`601`) đã sinh ra 2 task giống hệt nhau**.
  - **PT1b (`anh/PT1b.png`):** Gửi Ca 15 kèm header `Idempotency-Key: dtc241200006-bai-01` (`jobId = 602`, `"Nop bai co khoa"`). Lần gửi 1 tạo `taskNo = 3` và lưu khóa vào `TaskStore` rồi bị `lose-reply` trả `500`; lần thử lại 1 nhận **`Backend 200`** (không phải `201`) sau `1359 ms`. Kiểm tra Ca 16 chỉ tăng từ `count = 2` lên **`count = 3`** — tức **job `602` chỉ tạo duy nhất 1 task (`taskNo = 3`)**, không tăng thành 4.
- **Vai trò của `Idempotency-Key` và khái niệm Lũy đẳng (*idempotency*):**
  - Một thao tác là **lũy đẳng (*idempotent*)** nếu gọi 1 lần hay lặp lại nhiều lần đều dẫn đến cùng trạng thái dữ liệu (`GET`, `PUT`, `DELETE` vốn lũy đẳng, nhưng `POST` tạo mới thì không).
  - Header `Idempotency-Key` do máy khách sinh ra và được `WebApi` chuyển tiếp sang `BackendWorker`. Trong `TaskStore.Add`, `BackendWorker` lưu ánh xạ `key → BackendTaskResult` trong `ConcurrentDictionary`. Khi nhận yêu cầu thử lại mang cùng khóa `dtc241200006-bai-01`, Backend **bỏ qua việc tạo task mới** và trả về đúng kết quả cũ (`200 OK`, `replay: true`).
  - **Bài học vận hành:** Trong mạng phân tán không đáng tin cậy, muốn đạt hiệu quả xử lý đúng một lần thì phải kết hợp cơ chế thử lại với máy chủ lũy đẳng: `exactly-once ≈ at-least-once (retry) + idempotent server`.

#### 2) Phân tích chi tiết **PT2** — EduSubmit: dừng `Grading.Worker`
- **So với dự đoán:** Kết quả thực tế **khớp hoàn toàn** với dự đoán trước khi chạy.
- **Thành phần nào dừng, thành phần nào còn chạy & người dùng thấy gì:**
  - Chỉ duy nhất container `edusubmit-dtc241200006-grading-worker-1` bị dừng (`docker compose stop grading-worker`). Toàn bộ 4 container còn lại (`edusubmit-dtc241200006-submission-api-1`, `edusubmit-dtc241200006-notification-api-1`, `edusubmit-dtc241200006-rabbitmq-1`, `edusubmit-dtc241200006-analytics-worker-1`) vẫn chạy bình thường (`Up (healthy)`).
  - **Người dùng thấy gì (`anh/PT2a_1.png`):** Chức năng nộp bài vẫn hoạt động bình thường, trả **`HTTP 202 Accepted` (`status: Processing`)** ngay lập tức cho cả 3 lần nộp (`#603` từ `realtime-client`, `#604` và `#605` từ Ca 4). Riêng `realtime-client` kết nối SignalR tới `Notification.Api` thành công và đăng ký nhóm `submission:603`, nhưng chờ đủ `15s` vẫn chưa nhận được sự kiện `SubmissionGraded` nên thông báo *"Het thoi gian cho (15s)..."* rồi thoát an toàn.
  - **Vì sao bắt buộc dùng `--no-deps`:** Trong `EduSubmitCompose/compose.yaml`, service `realtime-client` khai báo `depends_on: [submission-api, notification-api, grading-worker]`. Nếu bỏ `--no-deps`, lệnh `docker compose run` sẽ tự động bật lại `grading-worker` trước khi chạy máy khách, làm sai lệch kịch bản phá thử.
- **Bài nộp có mất không, vì sao (hàng đợi bền)?**
  - **Không mất bất kỳ bài nộp nào.** Trên trang quản trị RabbitMQ (`anh/PT2a_2.png`, node `rabbit@rmq-dtc241200006`), tab **Queues and Streams** hiển thị hàng đợi `edusubmit.grading.jobs` có biểu tượng **`D` (`durable: true`)**, giữ nguyên **`Ready = 3, Unacked = 0, Total = 3`** (ứng với 3 bài `#603`, `#604`, `#605` đang chờ consumer).
  - Bài nộp không bị mất nhờ 3 cơ chế kết hợp: hàng đợi bền vững (`durable: true`), thông điệp gửi với `DeliveryMode = Persistent`, và consumer dùng xác nhận thủ công (`autoAck: false`, `BasicQos(prefetchCount: 1)` — chỉ gửi `BasicAck` sau khi chấm xong và phát sự kiện `submission.graded`).
- **Thứ tự chấm khi bật lại (`anh/PT2b.png`):**
  - Ngay sau lệnh `docker compose start grading-worker`, worker tự kết nối lại vào hàng đợi `edusubmit.grading.jobs` và rút lần lượt đúng thứ tự FIFO các bài đang tồn: **`#603` (`score=10`) → `#604` (`score=8`) → `#605` (`score=8`)**, sau đó phát đủ 3 sự kiện `submission.graded` sang exchange `edusubmit.submission.events` cho `Notification.Api` và `Analytics.Worker`.
- **Liên hệ khái niệm "lỗi một phần" (*partial failure*):**
  - Đây là đặc trưng quan trọng nhất của hệ thống phân tán: một thành phần (`grading-worker`) ngừng hoạt động không làm sập toàn hệ thống mà chỉ gây **suy giảm tính năng có kiểm soát (*graceful degradation*)** — người dùng vẫn nộp bài được, chỉ nhận điểm muộn hơn. Khi worker phục hồi, hệ thống tự bắt kịp phần việc tồn đọng mà không cần can thiệp dữ liệu thủ công.

#### 3) Phân tích chi tiết **PT3** — EduSubmit: dừng `RabbitMQ`
- **So với dự đoán:** Kết quả thực tế **khớp hoàn toàn** với dự đoán trước khi chạy.
- **Vai trò "phụ thuộc chung" (*shared dependency*):**
  - `edusubmit-dtc241200006-rabbitmq-1` là hạ tầng trung gian chung cho toàn bộ luồng bất đồng bộ của EduSubmit (giao job từ `Submission.Api` → `Grading.Worker`, phát sự kiện `submission.received`/`submission.graded` → `Notification.Api` và `Analytics.Worker`). Khi phụ thuộc chung này dừng (`Exited (0)`), toàn bộ luồng nghiệp vụ nộp–chấm–thông báo bị tê liệt đồng loạt dù các tiến trình .NET vẫn đang chạy.
- **`/health` hỏi gì và không hỏi gì (`anh/PT3a_1.png`, `anh/PT3a_2.png`):**
  - Endpoint `GET /health` (Ca 1) trên `Submission.Api` là **kiểm tra sự sống (*liveness* / health check nông)**: nó chỉ kiểm tra xem tiến trình ASP.NET Core có còn chạy và trả lời được HTTP hay không, **không kiểm tra kết nối tới phụ thuộc RabbitMQ (*readiness*)**.
  - Vì vậy trong lúc `edusubmit-dtc241200006-rabbitmq-1` đã `Exited (0)`, bảng `docker compose ps -a` vẫn báo `submission-api-1` và `notification-api-1` là **`Up (healthy)`** và Ca 1 vẫn trả **`HTTP 200 OK` `Healthy`** (4 ms); trong khi Ca 9 (`POST /api/submissions`) gọi nghiệp vụ thật cần đẩy message lên RabbitMQ lại thất bại ngay với **`HTTP 500 Internal Server Error`** sau `3760 ms` (do `BrokerUnreachableException`).
  - **Bài học vận hành:** Cần phân biệt rạch ròi `/health` (*còn sống?* – dùng để Docker/orchestrator quyết định có restart container không) và `/health/ready` (*đủ phụ thuộc để nhận việc?* – dùng để load balancer ngừng điều hướng request vào khi phụ thuộc hỏng), đúng như đã thiết kế trong `OpsDemo`.
- **Các dịch vụ có tự kết nối lại không (`anh/PT3b.png`)?**
  - **Có.** Sau khi chạy `docker compose start rabbitmq` và chờ 25 giây để RabbitMQ khởi động và mở lại cổng `5672`, các dịch vụ .NET (`Grading.Worker`, `Notification.Api`, `Analytics.Worker`) tự động khôi phục kết nối nhờ cơ chế *automatic recovery* của `RabbitMQ.Client` (và vòng lặp reconnect trong `Notification.Api`), còn `Submission.Api` mở kết nối mới cho mỗi request. Chạy `docker compose run --rm realtime-client` lập tức nộp thành công bài **`#607`** (`202 Accepted`) và nhận điểm realtime **`SignalR: submission 607 da cham xong, score=10`** mà không phải khởi động lại bất kỳ container .NET nào.
- **Bài nộp lúc RabbitMQ tắt ra sao (kiểm tra Ca 6)?**
  - Trong `EduSubmitCompose/src/Submission.Api/Program.cs`, khi nhận Ca 9, `SubmissionStore.Create` cấp mã **`#606`** (`_nextId` tăng từ `605` → `606`), sau đó gọi `publisher.PublishSubmissionAsync(...)`. Khi RabbitMQ tắt, lệnh publish ném `BrokerUnreachableException`, khối `catch` chủ động gọi **`store.Remove(submission.SubmissionId)`** để **xóa rollback `#606`** khỏi `SubmissionStore` rồi ném lỗi ra HTTP `500`.
  - Vì vậy: (1) bài nộp lúc RabbitMQ tắt **không vào được hàng đợi và cũng không để lại bản ghi "mồ côi" kẹt vĩnh viễn ở trạng thái `Processing`** (gọi Ca 6 `GET /api/submissions/606` trả `404 Not Found`), (2) bằng chứng thực tế là mã bài nộp kế tiếp ở `PT3b` tăng thẳng từ `#605` sang **`#607`** (bỏ qua `#606` đã thất bại). *(Nếu thiết kế thiếu bước rollback này, bài `#606` sẽ tồn tại mãi ở trạng thái `Processing` dù không bao giờ được chấm — sinh dữ liệu bất nhất).*

#### 4) Phân tích chi tiết **PT4** — EduSubmit: đặt `RabbitMq__HostName: localhost` cho `grading-worker`
- **So với dự đoán:** Kết quả thực tế **khớp hoàn toàn** với dự đoán trước khi chạy.
- **`localhost` trong container là gì (`anh/PT4.png`)?**
  - Mỗi container Docker chạy trong một **không gian mạng cô lập (*network namespace*)** với địa chỉ loopback `127.0.0.1` (`localhost`) riêng biệt. Khi sửa dòng 52 của `compose.yaml` thành `RabbitMq__HostName: localhost`, biến môi trường này khiến `edusubmit-dtc241200006-grading-worker-1` kết nối tới cổng `5672` trên **chính container `grading-worker-1`**, nơi không có RabbitMQ nào đang chạy.
  - Kết quả: ngay lúc khởi động ở dòng `CreateConnectionAsync`, worker ném `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable` → `ConnectFailureException: Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Vì ngoại lệ ở lần kết nối đầu chưa được bắt và service `grading-worker` không có `restart: on-failure`, tiến trình thoát hẳn với trạng thái **`Exited (139)`** (hiện rõ khi chạy `docker compose ps -a grading-worker`).
- **Vì sao ở Bài 7 dùng `localhost` vẫn chạy được?**
  - Ở Bài 7, `Grading.Worker`, `Submission.Api` và `Notification.Api` đều chạy bằng `dotnet run` **trực tiếp trên máy thật Windows**, còn container RabbitMQ được chạy với `-p 5672:5672` (ánh xạ cổng `5672` của container ra máy thật Windows). Khi đó, tiến trình trên máy thật gọi `localhost:5672` là gọi vào cổng đã được Docker publish trên máy thật nên kết nối thông suốt. Sang Bài 8, `Grading.Worker` nằm **bên trong container Linux riêng**, tách khỏi loopback của máy thật nên `localhost:5672` không còn nhìn thấy RabbitMQ nữa.
- **Vai trò của tên service (`rabbitmq`) và khôi phục sau phá thử:**
  - Docker Compose tự tạo mạng bridge nội bộ (`edusubmit-dtc241200006_default`) đi kèm máy chủ DNS nội bộ, tự động phân giải **tên service** khai báo trong `compose.yaml` (`rabbitmq`, `submission-api`, `notification-api`) sang IP nội bộ của container tương ứng (dùng cổng gốc bên trong container như `5672`, `8080`). Ký hiệu hai dấu gạch dưới `__` trong `RabbitMq__HostName` được .NET đọc thành khóa phân cấp `RabbitMq:HostName`.
  - Khi sửa lại dòng 52 về **`RabbitMq__HostName: rabbitmq`**, lưu file và chạy `docker compose up -d`, Docker Compose nhận biết chỉ có cấu hình của `grading-worker` thay đổi nên chỉ tạo lại duy nhất container `edusubmit-dtc241200006-grading-worker-1` và worker hoạt động `Up` bình thường trở lại (sau cùng tắt sạch bằng `docker compose down`).

---

## 4. Bài tập nâng cao (Phần 5 – Cộng điểm: BT4 `Analytics.Worker`)

- **Triển khai BT4 (không sửa `Grading.Worker` hay `Notification.Api`):**
  1. Tạo [EduSubmitCompose/docker/Analytics.Worker.Dockerfile](EduSubmitCompose/docker/Analytics.Worker.Dockerfile) theo cùng khuôn 2 giai đoạn (`sdk:10.0` → `runtime:10.0`) của `Grading.Worker.Dockerfile`.
  2. Bổ sung khối service `analytics-worker` trong [EduSubmitCompose/compose.yaml](EduSubmitCompose/compose.yaml) với `RabbitMq__HostName: rabbitmq`, `restart: on-failure`, `depends_on: { rabbitmq: { condition: service_healthy } }`.
  3. Cập nhật `src/Analytics.Worker/Program.cs` đọc biến môi trường `RabbitMq__HostName` (đúng hoa thường trên container Linux).
- **Kết quả kiểm chứng thực tế (`anh/B7a.png`, `anh/B7b.png`):**
  - `docker compose logs analytics-worker` ghi nhận đủ cả hai sự kiện `submission.received` và `submission.graded`: bài `#601` (`score=10`, `diem TB=10.00`), bài `#602` (`score=8`, `da nop=2, da cham=2, diem TB=9.00`).
  - Tab **Exchanges → `edusubmit.submission.events` → Bindings** trên RabbitMQ (`15672`) hiển thị đầy đủ 3 binding: `edusubmit.analytics.submission-events` (`submission.received`, `submission.graded`) song song với `edusubmit.notifications.submission-graded` (`submission.graded`).

---

## 5. Ảnh chụp minh chứng (lưu trong `Bai8/anh/`)

### 5.1. Minh chứng chạy đúng (`B1` – `B6` và `B7` cộng điểm BT4)

- [x] **`B1.png`** — OpsDemo chạy tay 2 tiến trình (`dotnet run`) + Ca 4 trả `200`, `"student": "dtc241200006"`, máy thật `"DESKTOP-35BLGGH"`, `elapsedMs: 313`:

  ![B1](anh/B1.png)

- [x] **`B2.png`** — OpsDemo bằng Docker Compose: `docker compose ps` (2 container `opsdemo-dtc241200006-... (healthy)`) + Ca 3 `"runMode": "docker-compose"`, `"backendUrl": "http://backendworker:8080"`:

  ![B2](anh/B2.png)

- [x] **`B3.png`** — OpsDemo Retry: Ca 6 (`200`, `elapsedMs: 1747`) + `docker compose logs -f webapi` thấy `[dtc241200006] Thu lai lan 1 sau 1246 ms`, `Thu lai lan 2 sau 364 ms`:

  ![B3](anh/B3.png)

- [x] **`B4.png`** — EduSubmit Compose: `docker compose ps` đủ 5 container `edusubmit-dtc241200006-...`, 3 `(healthy)` và đầy đủ cột `PORTS`:

  ![B4](anh/B4.png)

- [x] **`B5a.png` & `B5b.png`** — Máy khách trong container (`docker compose run --rm realtime-client` nộp `#601` nhận `score=10`) + RabbitMQ tab **Connections** (`Grading.Worker-dtc241200006`, `Analytics.Worker-dtc241200006`, `Notification.Api-dtc241200006`, `Cluster rabbit@rmq-dtc241200006`):

  ![B5a](anh/B5a.png)
  ![B5b](anh/B5b.png)

- [x] **`B6.png`** — VS Code mở `EduSubmitCompose/requests.http` + phản hồi Ca 5 (`200 OK`, `"submissionId": 601`, `"status": "Graded"`, `"score": 10`, `"studentId": "dtc241200006"`):

  ![B6](anh/B6.png)

- [x] **`B7a.png` & `B7b.png`** *(BT4 cộng điểm)* — `Analytics.Worker` trong Compose: log `docker compose logs analytics-worker` (`#601` 10đ, `#602` 8đ, `diem TB=9.00`) + tab **Exchanges → `edusubmit.submission.events` → Bindings** có hàng đợi `edusubmit.analytics.submission-events`:

  ![B7a](anh/B7a.png)
  ![B7b](anh/B7b.png)

### 5.2. Minh chứng 4 tình huống Phá thử (`PT1` – `PT4`)

- [x] **`PT1a.png` & `PT1b.png`** — OpsDemo `lose-reply`: không khóa bị tạo trùng 2 task (`job=601`, `count=2`, `PT1a`), có `Idempotency-Key` trả `Backend 200` không tạo trùng (`job=602`, `count=3`, `PT1b`):

  ![PT1a](anh/PT1a.png)
  ![PT1b](anh/PT1b.png)

- [x] **`PT2a_1.png`, `PT2a_2.png` & `PT2b.png`** — EduSubmit dừng `grading-worker` (`#603`–`#605`, `Ready = 3, Total = 3`) và bật lại chấm sạch lần lượt 3 bài:

  ![PT2a_1](anh/PT2a_1.png)
  ![PT2a_2](anh/PT2a_2.png)
  ![PT2b](anh/PT2b.png)

- [x] **`PT3a_1.png`, `PT3a_2.png` & `PT3b.png`** — EduSubmit dừng `rabbitmq` (`Exited (0)`, Ca 9 `500`, Ca 1 `200 Healthy`) và bật lại tự phục hồi, `realtime-client` nộp `#607` nhận `score=10`:

  ![PT3a_1](anh/PT3a_1.png)
  ![PT3a_2](anh/PT3a_2.png)
  ![PT3b](anh/PT3b.png)

- [x] **`PT4.png`** — EduSubmit đặt tạm `RabbitMq__HostName: localhost` cho `grading-worker` → `Exited (139)`, log `BrokerUnreachableException` (`127.0.0.1:5672`, `Connection refused`), sau đó đã sửa lại `rabbitmq`:

  ![PT4](anh/PT4.png)
