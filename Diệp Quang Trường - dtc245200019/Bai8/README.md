# Bài 8: Vận hành hệ thống phân tán với Docker Compose, Quan sát & Xử lý lỗi

- **Sinh viên:** Diệp Quang Trường — **MSSV:** `dtc245200019`
- **Mã job / bài nộp:** bắt đầu từ `1901`, `1902`, ... (`0019 × 100 + 1`)
- **SDK:** `.NET 10.0.403` (`net10.0`)

---

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                                             # Phần 2: 8 kỹ thuật vận hành trên 2 dịch vụ nhỏ
│   ├── OpsDemo.slnx
│   ├── compose.yaml                                     # webapi (:5000->8080) + backendworker (:5100->8080)
│   ├── .env                                             # MSSV=dtc245200019
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                                    # 18 ca thử (health, config, retry, lose-reply, PT1)
│   └── src/
│       ├── Shared/StudentInfo.cs                        # Dùng chung cho WebApi & BackendWorker
│       ├── WebApi/                                      # Cấu hình phân lớp, /health, /health/ready, Polly Retry, POST /api/jobs
│       └── BackendWorker/                               # Công tắc lỗi (/admin/fault), TaskStore lũy đẳng, BackgroundService, SIGTERM
│
├── EduSubmitCompose/                                    # Phần 3 + Phần 5 (BT3, BT4): EduSubmit trong Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml                                     # rabbitmq + submission-api + notification-api + grading-worker + analytics-worker + realtime-client
│   ├── .env                                             # MSSV=dtc245200019
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                                    # 9 ca thử REST & Health Check
│   ├── docker/                                          # 5 Dockerfile multi-stage (sdk:10.0 -> aspnet:10.0 / runtime:10.0)
│   └── src/
│       ├── EduSubmit.Contracts/                         # StudentInfo (1900+), Messages
│       ├── Submission.Api/                              # /health, --health, BT3 bắt lỗi RabbitMQ -> Failed (503)
│       ├── Notification.Api/                            # /health, --health, SignalR Hub, BT3 notifications.jsonl
│       ├── Grading.Worker/                              # BT3 retry kết nối RabbitMQ (1, 2, 4, 8s + jitter)
│       ├── Analytics.Worker/                            # BT4 đưa vào Docker Compose độc lập
│       └── Submission.RealtimeClient/                   # Profile "client" chạy bằng docker compose run --rm
│
├── anh/                                                 # Ảnh minh chứng chạy thật
│   ├── B1.png                                           # OpsDemo chạy 2 tiến trình + Ca 4 (200 OK)
│   ├── B2.png                                           # OpsDemo Docker Compose: ps, /api/config, /health/ready, SIGTERM
│   ├── B3.png                                           # EduSubmitCompose Docker Compose ps (5 container + machine ID)
│   ├── B4.png                                           # EduSubmitCompose End-to-End: realtime-client SignalR + Graded
│   ├── B5.png                                           # RabbitMQ Management API (Exchanges/Queues) & Analytics.Worker
│   ├── B6.png                                           # EduSubmit requests.http Ca 1–8 (Ca 5: 200 Graded)
│   ├── B7.png                                           # BT4 Analytics.Worker & BT3 Grading.Worker Retry RabbitMQ
│   ├── PT1a.png, PT1b.png                               # Phá thử PT1: lose-reply không khóa vs có Idempotency-Key
│   ├── PT2a.png, PT2b.png                               # Phá thử PT2: dừng grading-worker (202/timeout) -> bật lại chấm bù
│   ├── PT3a.png, PT3b.png                               # Phá thử PT3: dừng rabbitmq (/health 200, POST 503) -> bật lại phục hồi
│   └── PT4.png                                          # Phá thử PT4: sai HostName=localhost trong container grading-worker
└── README.md
```

---

## 2. Giải thích các kỹ thuật vận hành (Tiêu chí Giải thích)

1. **Cấu hình phân lớp (Layered Configuration):**
   - Thứ tự nạp mặc định: `appsettings.json` → `appsettings.{Environment}.json` → biến môi trường → đối số dòng lệnh. Nguồn nạp sau thắng nguồn trước.
   - `WebApi` dùng `AddEnvironmentVariables("DEMO_")` và nạp lại `AddCommandLine(args)` để biến môi trường `DEMO_RunMode=docker-compose` trong `compose.yaml` ghi đè `appsettings.json` mà không cần sửa code, đồng thời giữ đối số dòng lệnh là mức ưu tiên cao nhất.
2. **Health Check (`/health` vs `/health/ready` và `--health`):**
   - `/health` (*Liveness*): kiểm tra tiến trình còn sống hay không (`Predicate = _ => false`).
   - `/health/ready` (*Readiness*): kiểm tra dịch vụ có sẵn sàng làm việc không (gọi `/health` của `BackendWorker` 1 lần bằng `BackendNoRetry`, trả `503 Unhealthy` nếu Backend tắt).
   - Vì image `mcr.microsoft.com/dotnet/aspnet:10.0` **không có `curl`**, các API hỗ trợ cờ `--health` để Docker gọi `dotnet <App>.dll --health` tự kiểm tra `http://localhost:8080/health` và trả mã `0` (khỏe) hoặc `1` (ốm).
3. **Dockerfile hai giai đoạn (Multi-stage Build) & Docker Compose:**
   - Giai đoạn 1 (`sdk:10.0`) chép `.csproj` + `Shared/` trước để `dotnet restore` tận dụng Docker layer cache, sau đó mới chép code và `dotnet publish`. Giai đoạn 2 chỉ lấy thư mục `/app` sang image runtime (`aspnet:10.0` hoặc `runtime:10.0`) giúp image gọn nhẹ (~340 MB thay vì ~1,3 GB).
   - Trong Docker Compose, `localhost` bên trong mỗi container là chính container đó; các container giao tiếp qua **tên service** (`http://backendworker:8080`, `RabbitMq__HostName: rabbitmq`) trên mạng nội bộ của Compose. `depends_on` dùng `condition: service_healthy` (và `rabbitmq-diagnostics -q check_port_connectivity`) để đảm bảo dịch vụ phụ thuộc đã mở cổng trước khi các service .NET kết nối.
4. **Timeout, Retry (Exponential Backoff + Jitter) & Idempotency-Key:**
   - Dùng `AddStandardResilienceHandler` với `AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3`, `DelayBackoffType.Exponential` (`~1s, ~2s, ~4s`) và `UseJitter = true` (tránh hiệu ứng thundering herd khi nhiều client retry cùng lúc). Không đặt `client.Timeout = 5s` vì sẽ cắt ngang chuỗi retry.
   - Khi gặp lỗi **`lose-reply`** (*send-omission*: Backend đã xử lý xong nhưng trả `500`), retry của `WebApi` sẽ gửi lại `POST /api/tasks`. Nếu **không có `Idempotency-Key`**, Backend tạo ra 2 task trùng cho cùng 1 `jobId` (`PT1a`); nếu **có `Idempotency-Key`**, `TaskStore` nhận ra khóa đã tồn tại và trả kết quả cũ với `replay: true` (`PT1b` — tính **lũy đẳng**).
5. **Dừng êm (Graceful Shutdown — `SIGTERM` vs `SIGKILL`):**
   - `docker stop` gửi `SIGTERM` để .NET gọi `StopAsync`, xử lý nốt các task còn tồn và ghi log *"Tam biet!"* (mã thoát `0`) trong thời gian `ShutdownTimeout = 8s` (`stop_grace_period: 10s`). Ngược lại, `docker kill` gửi `SIGKILL` làm tiến trình dừng ngay lập tức (mã thoát `137`).

---

## 3. Kết quả chạy kiểm chứng thực tế trên `.NET 10` & `RabbitMQ`

- **Build:** cả `OpsDemo.slnx` và `EventDrivenNotificationSystem.slnx` build thành công với **`0 Warning(s), 0 Error(s)`**, và đã pull đủ 4 Docker image (`mcr.microsoft.com/dotnet/sdk:10.0`, `aspnet:10.0`, `runtime:10.0`, `rabbitmq:3-management`).
- **`B1.png` (`OpsDemo` chạy 2 tiến trình):** `BackendWorker` (`:5100`, `PID=6928`) và `WebApi` (`:5000`), `GET /api/status` trả `HTTP 200` (`"student":"dtc245200019"`, `elapsedMs: 327`).
- **`B2.png` (`OpsDemo` trên Docker Compose):** `docker compose ps` hiện 2 container `healthy`; `GET /api/config` trả `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"`; `GET /health/ready` trả `200 Healthy`; sau `docker compose stop backendworker` log ghi `Worker dang dung (SIGTERM)... Tam biet!` và `/health/ready` chuyển `503 Unhealthy`.
- **`B3.png` (`EduSubmitCompose` trên Docker Compose):** đủ 5 service (`rabbitmq`, `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`) trạng thái `Up`; `GET :5300/` trả mã container `"machine":"b904ab9746a6"` và `"student":"dtc245200019"`.
- **`B4.png` (End-to-End SignalR trong Compose):** `docker compose run --rm --no-deps realtime-client` kết nối `http://notification-api:8080/hubs/submissions`, nộp `1901`, nhận push `SignalR: submission 1901 da cham xong, score=8`, và `GET :5300/api/submissions/1901/notifications` trả `200 OK` (`Graded`).
- **`B5.png` (RabbitMQ & `Analytics.Worker` trong Compose):** RabbitMQ (`rmq-dtc245200019`) có đủ exchange `edusubmit.events`, `edusubmit.jobs`, các queue `edusubmit.grading.jobs`, `edusubmit.notifications`, `edusubmit.analytics` (`durable: true`), và `analytics-worker` đếm đủ số bài đã nhận/đã chấm.
- **`B6.png` (`EduSubmitCompose` `requests.http` Ca 1–8):** `/health` trả `200 Healthy`, `POST /api/submissions` trả `202` (`submissionId: 1901`), `GET /api/submissions/1901/notifications` trả `200 OK` (`status: "Graded"`, `score: 8`), `GET :5200/api/submissions/1901` giữ nguyên `"Processing"`, ca 7 trả `404`, ca 8 JSON hỏng trả `400`.
- **`B7.png` (Phần 5 — `BT3` & `BT4`):**
  - `BT4`: `Analytics.Worker` nhận đủ `submission.received` và `submission.graded` cho `1901` (`da nhan 1 bai, da cham 0 bai` → `da nhan 1 bai, da cham 1 bai`).
  - `BT3`: `Grading.Worker` khi không kết nối được RabbitMQ đã tự retry tăng dần kèm jitter (`[BT3 Retry 1/4] ... Cho 1192 ms`, `[BT3 Retry 2/4] ... Cho 2412 ms`).

![B1 - OpsDemo 2 tien trinh](anh/B1.png)
![B2 - OpsDemo Docker Compose](anh/B2.png)
![B3 - EduSubmitCompose ps](anh/B3.png)
![B4 - End-to-End SignalR](anh/B4.png)
![B5 - RabbitMQ & Analytics.Worker](anh/B5.png)
![B6 - EduSubmit requests.http](anh/B6.png)
![B7 - BT3 va BT4](anh/B7.png)

---

## 4. Phá thử `PT1` – `PT4`

| Ca | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| **PT1a** | `OpsDemo`: bật `lose-reply` 1 lần (`Ca 12`), gửi `POST /api/jobs` **không có** `Idempotency-Key` (`Ca 13`), xem `GET /api/tasks` (`Ca 16`) | Backend xử lý xong `taskNo: 1` rồi trả `500`; `WebApi` tưởng lỗi nên retry, Backend tạo thêm `taskNo: 2` cho cùng `jobId: 1901`. | `WebApi` log `Thu lai lan 1 sau 487 ms. Ly do: HTTP 500` và trả `201`; `GET /api/tasks` có **`count: 2`** với cả `taskNo: 1` và `taskNo: 2` cùng `jobId: 1901`. | Lỗi **bỏ sót khi gửi (*send-omission*)**: việc đã làm nhưng phản hồi mất. Retry mặc định áp dụng cho cả `POST`; khi thiếu khóa lũy đẳng sẽ tạo tác vụ trùng. | ![PT1a](anh/PT1a.png) |
| **PT1b** | Bật `lose-reply` 1 lần (`Ca 14`), gửi `POST /api/jobs` **có** `Idempotency-Key: dtc245200019-bai-01` (`Ca 15`), xem `GET /api/tasks` (`Ca 16`) | `WebApi` vẫn retry khi nhận `500`, nhưng chuyển tiếp `Idempotency-Key` nên lần 2 Backend trả kết quả cũ (`replay: true`), chỉ thêm đúng 1 task. | `Ca 15` trả `HTTP 200` với **`"replay": true`** (`taskNo: 3`, `jobId: 1902`); `GET /api/tasks` chỉ tăng thêm 1 task (`count: 3`). | Nhờ `Idempotency-Key` + `ConcurrentDictionary` trong `TaskStore`, thao tác `POST` trở nên **lũy đẳng**: retry an toàn mà không sinh trùng dữ liệu. | ![PT1b](anh/PT1b.png) |
| **PT2** | `EduSubmitCompose`: `docker compose stop grading-worker`, gửi `POST /api/submissions` 2 lần và chạy `realtime-client --no-deps` (`PT2a`), sau đó `start grading-worker` (`PT2b`) | `Submission.Api` vẫn nhận bài `202`, job dồn vào hàng đợi bền `edusubmit.grading.jobs`; `realtime-client` chờ hết 15s báo timeout; bật lại worker sẽ chấm hết theo thứ tự. | `PT2a`: `POST` trả `202 Accepted` (`1902`, `1903`), `realtime-client` (`1904`) báo `Qua thoi gian cho thong bao SubmissionGraded.`<br>`PT2b`: bật lại worker, `Grading.Worker` chấm bù đủ `1902`, `1903`, `1904` (`GET :5300/.../notifications` trả `200 OK Graded`). | Minh họa **lỗi một phần (*partial failure*)**: worker dừng không làm sập API; hàng đợi `durable: true` giữ an toàn mọi job chờ. | ![PT2a](anh/PT2a.png)<br>![PT2b](anh/PT2b.png) |
| **PT3** | `EduSubmitCompose`: `docker compose stop rabbitmq`, gửi `GET /health` và `POST /api/submissions` (`PT3a`), rồi `start rabbitmq` và nộp bài mới (`PT3b`) | `/health` của API vẫn `200 Healthy` vì tiến trình còn sống, nhưng `POST /api/submissions` lỗi `503 Failed` (`BT3`) do mất broker chung. | `PT3a`: `GET /health` vẫn `200 Healthy`, `POST /api/submissions` trả `503 Service Unavailable` (`Khong ket noi duoc RabbitMQ`, `Bai nop 1905 danh dau Failed`).<br>`PT3b`: bật lại `rabbitmq`, nộp bài mới `1906` (`202 Accepted`) và chấm thành công `200 OK Graded`. | **Phụ thuộc chung (Single Point of Failure)**: RabbitMQ là điểm trung gian cho cả API và Worker; `/health` chỉ kiểm tra tiến trình API. | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **PT4** | Sửa `RabbitMq__HostName: localhost` trong `compose.yaml` khối `grading-worker`, `docker compose up -d grading-worker`, xem `ps -a` & `logs` (`PT4`), rồi sửa lại `rabbitmq` | Worker trong container Linux tìm `localhost` (chính container worker, không có RabbitMQ) nên không kết nối được và retry/thoát. | `logs grading-worker` ghi `[BT3 Retry 1/4] ... [BT3 Retry 4/4] Chua ket noi duoc RabbitMQ (localhost): BrokerUnreachableException`. Sau khi sửa lại `rabbitmq` hệ thống chạy `Up` bình thường. | Trong Docker Compose, mỗi container là một máy riêng nên phải dùng **tên service** (`rabbitmq`), khác với chạy tay trên máy thật ở Bài 7 (`localhost`). | ![PT4](anh/PT4.png) |
