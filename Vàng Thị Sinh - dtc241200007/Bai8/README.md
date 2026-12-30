# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi (PI 8.2 – 8.3)

- **Họ và tên:** Vàng Thị Sinh
- **Mã sinh viên:** `dtc241200007`
  - 4 số cuối MSSV: `0007` → `IdBase = 700` (mã job `OpsDemo` và mã bài nộp `EduSubmit` bắt đầu từ `701`, `702`, …)
  - Tiền tố log: `[dtc241200007]`
  - Tên project Compose: `opsdemo-dtc241200007`, `edusubmit-dtc241200007`
  - Tên node RabbitMQ: `rabbit@rmq-dtc241200007`
- **Môi trường thực hiện:** Windows, `.NET 10.0.403`, Docker Desktop & Docker Compose, VS Code (REST Client)
- **Bài tập mở rộng đã thực hiện:** **BT3** (Chịu lỗi RabbitMQ: retry backoff+jitter trong `Grading.Worker`, `restart: on-failure`, `Submission.Api` đánh dấu `Failed` và trả `503`) và **BT4** (Đưa `Analytics.Worker` vào Docker Compose, không sửa `Grading.Worker`).

---

## 1. Cấu trúc thư mục nộp bài (`Bai8\`)

```text
Vàng Thị Sinh - dtc241200007\Bai8\
├── OpsDemo\                                 # Phần 2 – 8 kỹ thuật vận hành trên 2 dịch vụ nhỏ
│   ├── OpsDemo.slnx
│   ├── compose.yaml                         # Chạy 2 container: webapi (:5000->:8080) & backendworker (:5100->:8080)
│   ├── .env                                 # MSSV=dtc241200007 (được đưa lên GitHub)
│   ├── .dockerignore
│   ├── .gitignore                           # Bỏ bin/, obj/, .vs/; giữ !.env
│   ├── requests.http                        # 18 ca kiểm thử REST (health, config, retry, timeout, PT1)
│   └── src\
│       ├── Shared\StudentInfo.cs            # MSSV dùng chung qua <Compile Include=...>
│       ├── WebApi\
│       │   ├── Program.cs                   # Bản cuối (O10): --health, cấu hình phân lớp, /health & /health/ready,
│       │   │                                # retry+timeout (Resilience), POST /api/jobs + Idempotency-Key
│       │   ├── WebApi.csproj
│       │   ├── appsettings.json
│       │   ├── Dockerfile                   # Multi-stage: sdk:10.0 -> aspnet:10.0 + HEALTHCHECK
│       │   └── Properties\launchSettings.json
│       └── BackendWorker\
│           ├── Program.cs                   # Bản cuối (O6): --health, công tắc lỗi /admin/fault (fail/slow/lose-reply),
│           │                                # TaskStore lũy đẳng theo Idempotency-Key, DemoWorkerService, StopAsync
│           ├── BackendWorker.csproj
│           ├── appsettings.json
│           ├── Dockerfile                   # Multi-stage: sdk:10.0 -> aspnet:10.0 + HEALTHCHECK
│           └── Properties\launchSettings.json
├── EduSubmitCompose\                        # Phần 3 + Phần 5 – EduSubmit chạy bằng Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml                         # rabbitmq, submission-api, notification-api, grading-worker,
│   │                                        # analytics-worker (BT4), realtime-client (profile client)
│   ├── .env                                 # MSSV=dtc241200007 (được đưa lên GitHub)
│   ├── .dockerignore
│   ├── .gitignore                           # Bỏ bin/, obj/, .vs/; giữ !.env
│   ├── requests.http                        # 9 ca kiểm thử REST + PT3
│   ├── docker\
│   │   ├── Submission.Api.Dockerfile        # sdk:10.0 -> aspnet:10.0 + HEALTHCHECK
│   │   ├── Notification.Api.Dockerfile      # sdk:10.0 -> aspnet:10.0 + HEALTHCHECK
│   │   ├── Grading.Worker.Dockerfile        # sdk:10.0 -> runtime:10.0
│   │   ├── Analytics.Worker.Dockerfile      # BT4: sdk:10.0 -> runtime:10.0
│   │   └── Submission.RealtimeClient.Dockerfile
│   └── src\
│       ├── EduSubmit.Contracts\             # StudentInfo.cs (dtc241200007), Messages.cs
│       ├── Submission.Api\                  # /health, --health, tên máy, BT3 bắt lỗi RabbitMQ -> Failed + 503
│       ├── Notification.Api\                # /health, --health, trường machine, SignalR hub
│       ├── Grading.Worker\                  # BT3: retry kết nối RabbitMQ (1, 2, 4, 8s + jitter)
│       ├── Analytics.Worker\                # BT4: dịch vụ thứ ba bind submission.received + submission.graded
│       └── Submission.RealtimeClient\       # Máy khách console (nhận URL hai API qua đối số)
├── anh\                                     # Ảnh minh chứng: B1–B7, PT1a–PT4
└── README.md                                # Báo cáo kỹ thuật, kiểm thử, phá thử và bài tập mở rộng
```

---

## 2. Hướng dẫn chạy nhanh

### Chuẩn bị (Bước 0)
```powershell
dotnet --version
docker version
docker pull mcr.microsoft.com/dotnet/sdk:10.0
docker pull mcr.microsoft.com/dotnet/aspnet:10.0
docker pull mcr.microsoft.com/dotnet/runtime:10.0
docker pull rabbitmq:3-management
```
> **Lưu ý trên máy Windows có sẵn RabbitMQ Service (từ Bài 7):** Trước khi chạy `EduSubmitCompose` (Phần 3), tắt dịch vụ RabbitMQ chạy trực tiếp trên Windows (`Stop-Service RabbitMQ` ở PowerShell Administrator) hoặc xóa container cũ (`docker rm -f edusubmit-rabbitmq`) để không trùng cổng `5672` và `15672`.

### Phần 2 – `OpsDemo` (trong `Bai8\OpsDemo`)
- **Chạy tay (Bước O2–O6, để chụp B1):**
  ```powershell
  # Terminal 1
  dotnet run --project src/BackendWorker
  # Terminal 2
  dotnet run --project src/WebApi
  ```
- **Chạy bằng Docker Compose (Bước O8–O11, B2–B3, PT1):**
  ```powershell
  docker compose up -d --build
  docker compose ps
  docker compose logs -f webapi
  # Khi xong Phần 2 + PT1:
  docker compose down
  ```

### Phần 3 – `EduSubmitCompose` (trong `Bai8\EduSubmitCompose`)
```powershell
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
# Trang quản trị RabbitMQ: http://localhost:15672 (guest / guest)
# Khi xong toàn bộ Phần 3–5:
docker compose down
```

---

## 3. Giải thích các kỹ thuật vận hành & kiến trúc (phần lý thuyết trọng tâm)

### 3.1. Khái niệm Docker & Dockerfile nhiều giai đoạn (Multi-stage build)
- **Image** là gói chỉ đọc chứa mã đã biên dịch, runtime .NET và cấu hình (tương tự *class* trong C#). **Container** là một thực thể đang chạy từ image với tên máy (hostname) và IP nội bộ riêng (tương tự *object* tạo bằng `new`). **Dockerfile** mô tả các bước đóng gói image; **Docker Compose** (`compose.yaml`) mô tả và điều phối nhiều container chạy cùng nhau bằng một lệnh duy nhất.
- **Vì sao dùng Dockerfile 2 giai đoạn (`sdk:10.0` → `aspnet:10.0` hoặc `runtime:10.0`):**
  - Giai đoạn 1 (`AS build`) dùng image `mcr.microsoft.com/dotnet/sdk:10.0` (~1,3 GB) vì cần trình biên dịch để `restore` và `publish`.
  - Giai đoạn 2 chỉ lấy image runtime (`aspnet:10.0` ~340 MB cho Web API; `runtime:10.0` nhỏ hơn nữa cho các ứng dụng console như `Grading.Worker`, `Analytics.Worker`, `Submission.RealtimeClient`) và chỉ chép kết quả đã biên dịch bằng `COPY --from=build /app .`. Toàn bộ mã nguồn `.cs` và SDK nặng ~1 GB bị bỏ lại, giúp image cuối nhẹ hơn ~4 lần và an toàn hơn.
- **Vì sao chép `Shared/` / `EduSubmit.Contracts/` và tệp `.csproj` trước rồi mới chạy `RUN dotnet restore`:** Docker lưu kết quả từng lệnh thành một lớp cache (layer). Khi chỉ sửa mã `.cs` mà không thêm gói NuGet, lớp `restore` được tái sử dụng hoàn toàn, giúp các lần build sau nhanh hơn rất nhiều.
- **Vai trò của `.dockerignore`:** Loại bỏ `bin/`, `obj/`, `.vs/`, `*.user` trước khi gửi build context vào Docker daemon để tránh truyền file nặng và tránh lẫn tệp biên dịch Windows vào container Linux.

### 3.2. Cấu hình phân lớp (Layered Configuration)
- .NET nạp cấu hình theo thứ tự ưu tiên tăng dần (nguồn nạp sau ghi đè nguồn nạp trước):
  1. `appsettings.json` (mặc định: `RunMode = "appsettings.json"`, `BackendUrl = "http://localhost:5100"`).
  2. `appsettings.{Environment}.json`.
  3. Biến môi trường hệ thống & biến môi trường tiền tố `DEMO_` (`AddEnvironmentVariables("DEMO_")`: biến `DEMO_RunMode` ánh xạ thành khóa `RunMode`; hai dấu gạch dưới `__` thay cho dấu `:` trong khóa phân cấp, ví dụ `RabbitMq__HostName` → `RabbitMq:HostName`, `DEMO_Logging__LogLevel__Default` → `Logging:LogLevel:Default`).
  4. Đối số dòng lệnh (`--RunMode=dong-lenh`). Trong `WebApi/Program.cs` phải gọi lại `builder.Configuration.AddCommandLine(args)` **sau** `AddEnvironmentVariables("DEMO_")` để đối số dòng lệnh vẫn giữ mức ưu tiên cao nhất.
- **Ý nghĩa thực tế:** Cùng một mã nguồn C# (không sửa một dòng code nào), chạy tay dùng `http://localhost:5100`, còn chạy trong Docker chỉ cần ghi đè biến môi trường `BackendUrl=http://backendworker:8080` trong `compose.yaml`. Tương tự, `Submission.RealtimeClient` không sửa code từ Bài 7 mà chỉ nhận 2 đối số `http://submission-api:8080` và `http://notification-api:8080` qua `command:` trong `compose.yaml`.

### 3.3. Mạng nội bộ Docker Compose, tên service vs `localhost` và ánh xạ cổng (`ports`)
- Trong Docker Compose, mọi container trong cùng một `compose.yaml` nằm chung một mạng nội bộ có DNS tích hợp: **tên service cũng chính là tên máy (hostname)** để các container gọi nhau (`backendworker`, `rabbitmq`, `submission-api`, `notification-api`).
- Bên trong một container, `localhost` luôn chỉ **chính container đó**, không phải máy thật và không phải container khác. Do đó:
  - Giao tiếp **giữa các container** dùng `<tên-service>:<cổng-nội-bộ>` (ví dụ `http://backendworker:8080`, `RabbitMq__HostName: rabbitmq`, `http://submission-api:8080`).
  - Giao tiếp **từ máy thật vào container** đi qua cổng ánh xạ `ports: "<cổng-máy-thật>:<cổng-container>"` (`5000:8080`, `5200:8080`, `5300:8080`, `15672:15672`).
  - `grading-worker` và `analytics-worker` **không khai báo `ports`** vì không có dịch vụ ngoài nào gọi HTTP vào chúng; chúng chỉ chủ động kết nối ra `rabbitmq` trong mạng nội bộ.

### 3.4. Health check: Liveness (`/health`) vs Readiness (`/health/ready`) & `depends_on`
- **`/health` (Liveness — "còn sống không?"):** Cấu hình `Predicate = _ => false` nên không chạy kiểm tra phụ thuộc nào; chỉ cần tiến trình web còn trả `200 Healthy` là đủ. Docker dùng đường dẫn này trong `HEALTHCHECK` để gắn nhãn `(healthy)`.
- **`/health/ready` (Readiness — "làm được việc không?"):** Cấu hình `Predicate = c => c.Tags.Contains("ready")`, chạy `BackendReachableCheck` gọi `/health` của `BackendWorker` bằng `HttpClient` riêng tên `BackendNoRetry` (hỏi đúng 1 lần, timeout 2 giây, **không retry** để phản ánh trung thực trạng thái tức thời). Khi `BackendWorker` tắt, `/health` của `WebApi` vẫn trả `200 Healthy` (vì tiến trình WebApi vẫn sống) nhưng `/health/ready` trả `503 Unhealthy` (chưa phục vụ được nghiệp vụ).
- **Chế độ tự khám `--health` thay cho `curl`:** Image `mcr.microsoft.com/dotnet/aspnet:10.0` không cài sẵn `curl`. Đoạn `if (args.Contains("--health"))` ở đầu `Program.cs` cho phép Docker chạy `dotnet WebApi.dll --health` để chính chương trình tự gọi `http://localhost:8080/health` và thoát với mã `0` (khỏe) hoặc `1` (ốm). Vì có câu lệnh `return 0/1` ở đầu tệp top-level, cuối tệp bắt buộc phải có `return 0;` sau `app.Run();` (nếu thiếu sẽ báo lỗi biên dịch `CS0161`).
- **`depends_on` với `condition: service_healthy`:** Dạng ngắn `depends_on: [rabbitmq]` chỉ chờ container vừa khởi chạy (process chưa sẵn sàng). Dùng `condition: service_healthy` kết hợp với `rabbitmq-diagnostics -q check_port_connectivity` (thay cho `ping` chỉ kiểm tra tiến trình) đảm bảo cổng AMQP `5672` đã thực sự mở trước khi các dịch vụ .NET khởi động.

### 3.5. Log có cấu trúc (Structured Logging), Timeout, Retry (Backoff + Jitter) & Lũy đẳng (`Idempotency-Key`)
- **Log có cấu trúc:** Viết `log.LogInformation("{Tag} Nhan GET /api/work lan {Calls}", ...)` lưu `{Tag}`, `{Calls}`, `{PID}`, `{Machine}`, `{ElapsedMs}` dưới dạng các cặp khóa–giá trị có tên thay vì nối chuỗi thuần, giúp hệ thống thu thập log lọc/truy vấn chính xác theo từng trường.
- **Timeout và Retry đúng cách (`AddStandardResilienceHandler`):**
  - `AttemptTimeout = 2s`: giới hạn thời gian cho **mỗi lần thử** (nếu Backend chậm 3s như chế độ `slow`, lần thử bị ngắt với `TimeoutRejectedException` và chuyển sang thử lại).
  - `TotalRequestTimeout = 15s`: giới hạn cho **cả chuỗi thử** (1 lần đầu + `MaxRetryAttempts = 3` lần thử lại = tối đa 4 lần). Phải **bỏ `client.Timeout = 5s`** vì timeout của `HttpClient` bao trùm toàn bộ chuỗi thử lại và sẽ cắt ngang các lần retry.
  - `BackoffType = Exponential` (`Delay = 1s` → chờ ~1s, ~2s, ~4s) kết hợp `UseJitter = true` (cộng/trừ nhiễu ngẫu nhiên nên số mili giây trong log không tròn): tránh hiện tượng hàng loạt client thử lại cùng một thời điểm làm sập dịch vụ đang hồi phục (*thundering herd*).
  - **Giới hạn của retry:** Retry chỉ che được **lỗi tạm thời** (như `fail x 2` hoặc `slow x 1`, người dùng vẫn nhận `200` chỉ hơi chậm hơn), **không cứu được lỗi kéo dài** (như `fail x 10` → sau 4 lần thử phải trả `503` thay vì cố thử vô hạn).
- **5 dạng lỗi phân tán & Lũy đẳng (`Idempotency-Key`):**
  - Trong 5 dạng lỗi (Crash, Omission gồm receive-omission & send-omission, Timing, Response, Arbitrary): `fail` mô phỏng *receive-omission / quá tải*, `slow` mô phỏng *timing failure*, và `lose-reply` mô phỏng **send-omission (bỏ sót khi gửi)** — máy chủ đã xử lý xong nhưng phản hồi bị mất.
  - Vì `StandardResilienceHandler` mặc định retry cả phương thức `POST`, khi gặp `lose-reply` (trả `500` sau khi đã tạo task), `WebApi` gửi lại `POST /api/tasks`. Nếu không có khóa chống trùng, Backend tạo **2 task trùng nhau** cho cùng một yêu cầu. Khi gắn header `Idempotency-Key`, `WebApi` chuyển tiếp khóa đó sang `BackendWorker`; `TaskStore.Add` kiểm tra `_byKey` thấy khóa đã tồn tại nên **không tạo task mới** mà trả về kết quả cũ với `replay: true` (`200 OK`) — đảm bảo tính **lũy đẳng (idempotency)**.

### 3.6. Dừng êm (Graceful Shutdown) vs Giết ngay (`docker stop` vs `docker kill`)
| Tiêu chí | `docker stop backendworker` | `docker kill backendworker` |
| :--- | :--- | :--- |
| Tín hiệu gửi tới PID 1 | `SIGTERM` ("vui lòng dừng lại") | `SIGKILL` (chấm dứt lập tức từ kernel) |
| Hành vi ứng dụng .NET | Gọi `DemoWorkerService.StopAsync`, xử lý nốt các task đang chờ (`ProcessPending`), ghi log `Tam biet!` rồi thoát | Không kịp chạy `StopAsync`, không kịp ghi log hay giải phóng tài nguyên |
| Thời gian chờ | `stop_grace_period: 10s` (Docker) > `ShutdownTimeout = 8s` (.NET) để .NET luôn dừng êm kịp trước khi bị cưỡng chế | 0 giây |
| Mã thoát (`docker compose ps -a`) | `Exited (0)` | `Exited (137)` (`128 + 9` của `SIGKILL`) |

---

## 4. Bảng tổng hợp kết quả kiểm thử (Phần 1–3)

| Phần | Mã ca | Nội dung kiểm thử | Kết quả thực tế với MSSV `dtc241200007` | Trạng thái |
| :--- | :--- | :--- | :--- | :--- |
| Chuẩn bị | `P0-1` | Kiểm tra `.NET 10`, Docker & 4 image | `.NET 10.0.403`; đủ 4 image `sdk:10.0`, `aspnet:10.0`, `runtime:10.0`, `rabbitmq:3-management` | ĐẠT |
| OpsDemo | `O1-1`, `O1-2` | Tạo `OpsDemo.slnx`, 2 project, `StudentInfo.cs` dùng chung | `dotnet build` 0 Warning, 0 Error; `OpsDemo.slnx` có 2 project `WebApi`, `BackendWorker` | ĐẠT |
| OpsDemo | `O2-1`..`O2-3` | `BackendWorker` cổng `5100` | Trang chào có `[dtc241200007]`, `/api/work` trả JSON `student: "dtc241200007"`, `calls` tăng dần, log có cấu trúc | ĐẠT |
| OpsDemo | `O3-1`..`O3-3` | `WebApi` (:5000) gọi `BackendWorker` (:5100) (**B1**) | Ca 4 trả `200`, `webapi` và `backend.backend` cùng tên máy thật (`DESKTOP-4B8E2OS`); tắt Backend → Ca 4 trả `503 HttpRequestException` (lỗi một phần) | ĐẠT |
| OpsDemo | `O4-1`..`O4-4` | Cấu hình phân lớp 3 lần chạy | Lần 1: `appsettings.json` → Lần 2 (`$env:DEMO_RunMode`): `bien-moi-truong` → Lần 3 (`--RunMode=dong-lenh`): `dong-lenh` thắng tất cả | ĐẠT |
| OpsDemo | `O5-1`..`O5-3` | `/health` và `/health/ready` | Backend chạy: cả hai `200 Healthy`; tắt Backend: Ca 1 (`/health`) vẫn `200 Healthy`, Ca 2 (`/health/ready`) trả `503 Unhealthy` | ĐẠT |
| OpsDemo | `O6-1`..`O6-3` | Backend đầy đủ + công tắc lỗi (chưa có retry) | `DemoWorkerService` chạy nền (`[dtc241200007] Worker bat dau`); bật `fail x 2` rồi gọi Ca 4 3 lần → 2 lần đầu `503`, lần 3 `200` | ĐẠT |
| OpsDemo | `O7` | Multi-stage Dockerfile + `.dockerignore` | 2 Dockerfile (`sdk:10.0` → `aspnet:10.0`), `HEALTHCHECK` dùng `--health`, image ~340 MB | ĐẠT |
| OpsDemo | `O8-1`..`O8-6` | `compose.yaml` chạy 2 container (**B2**) | `backendworker` Healthy trước rồi `webapi` mới Started; `docker compose ps` hiện 2 container `opsdemo-dtc241200007-*` `(healthy)`; Ca 3 có `runMode: "docker-compose"`, `backendUrl: "http://backendworker:8080"`; Ca 4 có `webapi` và `backend.backend` là 2 mã container 12 ký tự khác nhau | ĐẠT |
| OpsDemo | `O9-1`..`O9-5` | Timeout + Retry `AddStandardResilienceHandler` (**B3**) | Ca 5→6 (`fail x 2`): **vẫn `200`** sau ~2–3s (`elapsedMs > 1000`), log có `Thu lai lan 1`, `Thu lai lan 2` số ms không tròn (jitter); Ca 7→8 (`slow 3000ms`): `200`, log `TimeoutRejectedException`; Ca 9→10 (`fail x 10`): `503` sau đủ 4 lần; Ca 11: `204` | ĐẠT |
| OpsDemo | `O10-1`..`O10-3` | `POST /api/jobs` + `Idempotency-Key` + 18 ca `requests.http` | Ca 18 trả `201`, `jobId: 701`; Ca 16 thấy task và sau ~5s chuyển `done: true`; Ca 17 JSON hỏng trả `400 Bad Request` | ĐẠT |
| OpsDemo | `O11-1`..`O11-4` | Dừng êm, giết ngay, quan sát | `docker compose stop` in `[dtc241200007] Worker dang dung (SIGTERM)... Tam biet!` (`Exited (0)`); `docker compose kill` → `Exited (137)`; `docker stats` mỗi container vài chục MiB; `docker images` ~340 MB | ĐẠT |
| EduSubmit | `E1-1`, `E2-1` | Chép Bài 7 + thêm `/health`, `--health`, tên máy | `dotnet build` 0 Warning, 0 Error; giữ nguyên MSSV `dtc241200007` (`701`, `702`...) | ĐẠT |
| EduSubmit | `E3`, `E4`, `E5-1`, `E5-2` | Dockerfile + `compose.yaml` + chạy 1 lệnh (**B4**) | Build thành công các image `edusubmit/*:bai8`; `docker compose ps` hiện các container `edusubmit-dtc241200007-*` Up, 3 container `(healthy)` (`rabbitmq`, `submission-api`, `notification-api`), đúng cột `PORTS` (`5200`, `5300`, `5672`, `15672`) | ĐẠT |
| EduSubmit | `E6-1`..`E6-3` | Máy khách trong container + trang quản trị RabbitMQ (**B5**) | `docker compose run --rm realtime-client` kết nối SignalR tới `http://notification-api:8080/hubs/submissions`, nộp bài `701` và nhận `score=8` sau ~2s; góc phải trang quản trị hiện `rabbit@rmq-dtc241200007`; tab **Connections** hiện `Grading.Worker-dtc241200007`, `Notification.Api-dtc241200007` (và `Analytics.Worker-dtc241200007`) | ĐẠT |
| EduSubmit | `E7-1`..`E7-7` | Kiểm thử 9 ca `requests.http` (**B6**) | Ca 1–2: `200 Healthy`; Ca 3: `student: "dtc241200007"`, `machine` là mã container 12 ký tự; Ca 4: `202 Processing`; Ca 5: `200 Graded`, `score: 8`; Ca 6: `200 Processing` (đúng thiết kế Bài 7); Ca 7: `404`; Ca 8: `400` | ĐẠT |

---

## 5. Phá thử PT1–PT4

### Bảng tóm tắt 4 ca phá thử

| Ca | Dự đoán (ghi trước khi chạy) | Thao tác | Kết quả thật | Giải thích & Khái niệm liên quan | Ảnh |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PT1** (`OpsDemo`: `lose-reply`) | **PT1a (không khóa):** Backend đã tạo task nhưng trả 500 giả mất phản hồi → `WebApi` tự thử lại `POST`, làm Backend tạo **2 task trùng nhau** cho cùng 1 `jobId`.<br>**PT1b (có `Idempotency-Key`):** `WebApi` vẫn thử lại sau 500, nhưng Backend nhận ra khóa trùng và trả lại kết quả cũ (`replay: true`), chỉ tạo **1 task duy nhất**. | Bật `lose-reply x 1` (Ca 12) → gửi Ca 13 (không khóa) → Ca 16 (`PT1a`). Bật lại `lose-reply x 1` (Ca 14) → gửi Ca 15 (`Idempotency-Key: dtc241200007-bai-01`) → Ca 16 (`PT1b`). | **PT1a:** Ca 13 trả `201` sau ~1,2s (sau 1 lần retry vì HTTP 500), nhưng Ca 16 cho thấy **2 task** (`taskNo: 1` và `taskNo: 2`) mang cùng `jobId` và cùng tiêu đề.<br>**PT1b:** Ca 15 trả `200 OK` sau ~1,1s với `replay: true`, `taskNo: 3`; Ca 16 chỉ có **đúng 1 task** cho `jobId` của Ca 15. | Đúng dự đoán. `lose-reply` là lỗi **bỏ sót khi gửi (send-omission)** (1 trong 5 dạng lỗi phân tán). Vì `StandardResilienceHandler` retry cả `POST`, việc gửi lại không an toàn sẽ gây **trùng lặp nghiệp vụ** (tạo 2 task). Gắn `Idempotency-Key` giúp biến thao tác `POST` thành **lũy đẳng (idempotent)**. | ![PT1a](anh/PT1a.png)<br>![PT1b](anh/PT1b.png) |
| **PT2** (`EduSubmit`: dừng `grading-worker`) | Khi dừng `grading-worker`, `submission-api`, `notification-api` và `rabbitmq` vẫn chạy bình thường. Người dùng vẫn nộp bài được (`202 Processing`) nhưng không nhận được điểm (máy khách quá giờ 15s). Các bài nộp không bị mất mà tích tụ trong hàng đợi bền `edusubmit.grading.jobs` (`Ready = 3`, `Consumers = 0`), đến khi bật lại worker sẽ được chấm lần lượt. | `docker compose stop grading-worker` → `docker compose run --rm --no-deps realtime-client` → gửi Ca 4 thêm 2 lần → xem tab Queues (`PT2a`) → `docker compose start grading-worker` → xem log (`PT2b`). | `realtime-client` nộp bài nhận `202 Processing` rồi báo `Qua thoi gian cho thong bao SubmissionGraded.` sau 15s; 2 lần gửi Ca 4 đều trả `202 Processing`. Tab Queues cho thấy hàng đợi `edusubmit.grading.jobs` (`Features: D`) có **`Ready = 3`, `Consumers = 0`**. Sau khi `start grading-worker`, worker lập tức chấm lần lượt cả 3 bài tồn đúng thứ tự vào trước–chấm trước (FIFO), mỗi bài cách nhau ~2 giây, hàng đợi về `Ready = 0`. | Đúng dự đoán. Đây là **lỗi một phần (partial failure)**: dịch vụ chấm bài tạm dừng nhưng API nhận bài vẫn hoạt động độc lập. Nhờ **hàng đợi bền (`durable: true`)** và tin nhắn `Persistent = true`, bài nộp không bị mất. Lệnh chạy máy khách bắt buộc có `--no-deps` vì `realtime-client` có `depends_on: grading-worker`, nếu thiếu Docker sẽ tự bật lại worker làm hỏng thí nghiệm. | ![PT2a](anh/PT2a.png)<br>![PT2b](anh/PT2b.png) |
| **PT3** (`EduSubmit`: dừng `rabbitmq`) | RabbitMQ là phụ thuộc chung nên khi dừng nó, việc nộp bài mới (Ca 9) sẽ thất bại (bản gốc trả `500`, bản BT3 đánh dấu `Failed` và trả `503`). Tuy nhiên Ca 1 (`GET /health` của `Submission.Api`) vẫn trả `200 Healthy` vì `/health` chỉ kiểm tra tiến trình còn sống. Khi bật lại RabbitMQ (chờ 25–30s), các dịch vụ kết nối lại và nộp bài mới thành công. | `docker compose stop rabbitmq` → gửi Ca 9 rồi Ca 1 → `docker compose ps` (`PT3a`) → `docker compose start rabbitmq` (chờ 25–30s) → nộp bài mới (`PT3b`) → gửi Ca 6 với mã bài nộp ở Ca 9. | Ca 9 trả **`503 Service Unavailable`** (thông báo `Khong the gui bai nop sang RabbitMQ`, `status: "Failed"` do BT3), trong khi Ca 1 vẫn trả **`200 Healthy`** và `docker compose ps` vẫn báo `submission-api` `(healthy)`. Sau khi `start rabbitmq` và chờ ~30s, nộp bài mới chạy trơn tru và nhận `Graded, score=8`. Gửi Ca 6 với mã bài nộp ở bước 2 trả về **`status: "Failed"`** (thay vì kẹt mãi ở `Processing`). | Đúng dự đoán. RabbitMQ là **phụ thuộc chung (shared dependency / single point of failure)** giữa API, Worker và Notification. `/health` là **liveness check** (chỉ hỏi tiến trình còn sống, không kiểm tra kết nối RabbitMQ) nên vẫn `Healthy`. Sau khi RabbitMQ bật lại, cơ chế tự phục hồi kết nối (`AutomaticRecoveryEnabled` / `restart: on-failure`) giúp hệ thống tự hoạt động lại bình thường. | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **PT4** (`EduSubmit`: đặt `localhost` cho worker) | Sửa `RabbitMq__HostName: localhost` trong khối `grading-worker` sẽ khiến worker **không kết nối được RabbitMQ** (lỗi `BrokerUnreachableException` / `Connection refused` tới `127.0.0.1:5672`), retry hết các lần thử rồi thoát với mã lỗi khác 0. | Sửa tạm `RabbitMq__HostName: localhost` trong `compose.yaml` → `docker compose up -d` → chờ kết quả `docker compose ps -a` và `docker compose logs grading-worker` (`PT4`) → sửa lại `rabbitmq` và `docker compose up -d`. | `docker compose logs grading-worker` ghi rõ các lần thử kết nối tới `localhost` thất bại (`BrokerUnreachableException` / `Connection refused`) và container dừng/khởi động lại lỗi trong `docker compose ps -a`. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, `grading-worker` kết nối ngay lần đầu và ở trạng thái `Up`. | Đúng dự đoán. Trong container Linux, **`localhost` là chính container `grading-worker`** — bên trong nó không có tiến trình RabbitMQ nào lắng nghe cổng `5672`. Ở Bài 7 dùng `localhost` vẫn chạy vì mọi tiến trình chạy chung trên cùng máy thật Windows (dùng chung loopback `127.0.0.1`). Trong Docker Compose phải dùng **tên service `rabbitmq`** để DNS nội bộ phân giải sang IP của container RabbitMQ. Đã khôi phục về `rabbitmq` trong bài nộp. | ![PT4](anh/PT4.png) |

---

### Chi tiết giải thích bổ sung cho từng ca phá thử

#### PT1 – `OpsDemo`: Backend làm xong nhưng “mất phản hồi” (`lose-reply`)
- **Phân loại lỗi:** Thuộc nhóm **Omission failure — cụ thể là Send-Omission (bỏ sót khi gửi)**: `BackendWorker` nhận được yêu cầu, đã thực thi nghiệp vụ (`store.Add` tạo task trong `TaskStore`) nhưng giả lập phản hồi bị mất trên đường truyền về bằng cách trả `500 Internal Server Error`.
- **Hành vi của `WebApi`:** `AddStandardResilienceHandler` coi HTTP `500` là lỗi tạm thời nên tự động thực hiện **retry** sau ~1 giây (`Thu lai lan 1 sau ... ms. Ly do: HTTP 500`), kể cả khi yêu cầu là `POST`.
- **So sánh kết quả:**
  - **Không có `Idempotency-Key` (PT1a):** Lần gửi đầu tạo `task #1` (trả `500`), lần thử lại tạo thêm `task #2` (trả `201 Created`). Kết quả có **2 task** cho cùng 1 `jobId` — trong hệ thống thật điều này tương đương **tạo 2 đơn hàng / trừ tiền 2 lần**.
  - **Có `Idempotency-Key: dtc241200007-bai-01` (PT1b):** Lần gửi đầu tạo `task #3` và lưu ánh xạ `key -> task #3` trong `_byKey` (rồi giả lập trả `500`). Khi `WebApi` retry và chuyển tiếp nguyên vẹn header `Idempotency-Key`, `BackendWorker` tra thấy khóa đã tồn tại, ghi log `(TRUNG KHOA - tra lai ket qua cu)` và trả về `200 OK` với `replay: true`, **không tạo thêm task mới**.
- **Bài học:** Retry trên các thao tác thay đổi trạng thái (`POST`) **chỉ an toàn khi bên nhận thiết kế lũy đẳng (idempotent)** thông qua `Idempotency-Key`.

#### PT2 – `EduSubmit`: Dừng `Grading.Worker`
- **Thành phần còn chạy vs dừng:** `rabbitmq`, `submission-api`, `notification-api` và `analytics-worker` đều vẫn `Up`/`(healthy)`; chỉ riêng `grading-worker` dừng (`Exited (0)`).
- **Trải nghiệm người dùng:** `Submission.Api` vẫn nhận bài bình thường (`202 Accepted`, `Processing`); `Submission.RealtimeClient` kết nối SignalR được và nộp bài thành công nhưng không nhận được sự kiện `SubmissionGraded` trong 15 giây nên báo quá giờ.
- **Độ bền dữ liệu & thứ tự chấm:** Không có bài nộp nào bị mất vì hàng đợi `edusubmit.grading.jobs` được khai báo **`durable: true`** và message đặt **`Persistent = true`**. Trên RabbitMQ Management, 3 bài nằm chờ (`Ready = 3`, `Consumers = 0`). Khi chạy `docker compose start grading-worker`, worker tiêu thụ lần lượt từng bài theo đúng thứ tự FIFO (mỗi bài 2 giây) và phát sự kiện `submission.graded` bình thường.
- **Lý do dùng `--no-deps`:** Trong `compose.yaml`, `realtime-client` khai báo `depends_on: [submission-api, notification-api, grading-worker]`. Nếu chỉ chạy `docker compose run --rm realtime-client`, Docker Compose sẽ tự động bật lại `grading-worker` trước khi chạy client, làm sai kịch bản thử nghiệm.

#### PT3 – `EduSubmit`: Dừng `RabbitMQ`
- **Phụ thuộc chung:** Khác với PT2 (chỉ hỏng 1 worker nên nhận bài vẫn ổn), `RabbitMQ` là hạ tầng trung gian mà **tất cả** dịch vụ đều phụ thuộc. Khi RabbitMQ tắt, luồng nhận bài, chấm bài và phát thông báo đều bị gián đoạn.
- **`/health` hỏi gì và không hỏi gì:** Đường dẫn `GET /health` của `Submission.Api` chỉ là kiểm tra **liveness** (tiến trình ASP.NET Core còn phản hồi HTTP 200), **không kiểm tra** xem có kết nối được tới RabbitMQ hay không. Vì vậy Ca 1 vẫn trả `200 Healthy` dù Ca 9 (`POST /api/submissions`) thất bại. (Muốn phản ánh tình trạng RabbitMQ cần thêm Readiness check `/health/ready` tương tự `OpsDemo`).
- **Tự phục hồi & xử lý bài nộp lúc RabbitMQ tắt:** Khi `docker compose start rabbitmq` và chờ ~25–30 giây để broker mở cổng `5672`, các consumer của `RabbitMQ.Client` tự khôi phục kết nối (kết hợp `restart: on-failure` của BT3), bài nộp mới được chấm và trả điểm bình thường. Riêng bài nộp tạo ra lúc RabbitMQ tắt (bước 2): nhờ cải tiến BT3, `Submission.Api` bắt ngoại lệ `BrokerUnreachableException`, cập nhật trạng thái thành **`Failed`** trong `SubmissionStore` và trả mã **`503 Service Unavailable`** thay vì trả `500` và để kẹt mãi ở `Processing`.

#### PT4 – `EduSubmit`: Đặt `localhost` cho `Grading.Worker`
- **Nguyên nhân lỗi:** Mỗi container có network namespace riêng; địa chỉ `localhost` (`127.0.0.1`) bên trong `edusubmit-dtc241200007-grading-worker-1` trỏ về chính container worker đó, nơi không có RabbitMQ nào mở cổng `5672`.
- **So sánh với Bài 7:** Ở Bài 7, tất cả ứng dụng `.NET` chạy trực tiếp trên máy thật Windows, và RabbitMQ cũng ánh xạ/nghe trực tiếp trên cổng `5672` của máy thật Windows, nên dùng `localhost` vẫn kết nối được.
- **Cách sửa chuẩn trong Docker Compose:** Dùng **tên service `rabbitmq`** (`RabbitMq__HostName: rabbitmq`) để DNS nội bộ của mạng Compose phân giải sang IP của container `rabbitmq`. Sau khi chụp ảnh `PT4.png`, cấu hình đã được khôi phục về `RabbitMq__HostName: rabbitmq`.

---

## 6. Bài tập mở rộng (Phần 5 – Cộng tối đa 0,5 điểm)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
1. **Retry kết nối RabbitMQ lúc khởi động trong `Grading.Worker/Program.cs`:**
   - Cài đặt hàm `ConnectWithRetryAsync` thử kết nối tối đa 5 lần (1 lần đầu + 4 lần thử lại) với độ trễ tăng theo cấp số nhân **`1, 2, 4, 8` giây** cộng thêm **jitter ngẫu nhiên `100–500 ms`** (áp dụng đúng kỹ thuật backoff + jitter của Bước O9 cho RabbitMQ).
   - Mỗi lần thất bại đều ghi log có tiền tố `[dtc241200007]`, giúp worker chịu được tình huống khởi động trước khi RabbitMQ mở cổng `5672`.
2. **Chính sách tự khởi động lại `restart: on-failure:3` trong `EduSubmitCompose/compose.yaml`:**
   - Áp dụng cho `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`: nếu tiến trình thoát vì lỗi (mã thoát khác 0), Docker tự động khởi động lại container; còn khi người quản trị chủ động chạy `docker compose stop` (PT2), Docker giữ nguyên trạng thái dừng.
3. **Xử lý lỗi gửi job rõ ràng trong `Submission.Api/Program.cs`:**
   - Bổ sung `SubmissionStore.MarkFailed(int submissionId)`.
   - Khi `publisher.PublishAsync` ném ngoại lệ (ví dụ `BrokerUnreachableException` lúc RabbitMQ dừng ở PT3), API bắt lỗi, đánh dấu bài nộp sang trạng thái **`Failed`**, ghi log lỗi và trả về **`503 Service Unavailable`** (`ProblemDetails` kèm `submissionId`, `status: "Failed"`, và tên/thông điệp ngoại lệ). Nhờ đó `GET /api/submissions/{id}` phản ánh đúng thực tế `Failed` thay vì giữ trạng thái giả `Processing`.

### BT4 – Đưa dịch vụ thứ ba `Analytics.Worker` vào Docker Compose (không sửa `Grading.Worker`)
- Tạo [docker/Analytics.Worker.Dockerfile](EduSubmitCompose/docker/Analytics.Worker.Dockerfile) theo khuôn multi-stage (`sdk:10.0` → `runtime:10.0`), giống `Grading.Worker.Dockerfile`.
- Thêm khối service `analytics-worker` vào [EduSubmitCompose/compose.yaml](EduSubmitCompose/compose.yaml) với `RabbitMq__HostName: rabbitmq` và `depends_on: rabbitmq (service_healthy)`, **không cần sửa bất kỳ dòng nghiệp vụ nào của `Grading.Worker`**.
- Kiểm tra trên trang quản trị RabbitMQ (`http://localhost:15672`) → tab **Exchanges** → `edusubmit.submission.events` → mục **Bindings**: ngoài hàng đợi của `Notification.Api` (`edusubmit.notifications.submission-graded`), xuất hiện thêm hàng đợi bền `edusubmit.analytics.submission-events` bind hai routing key `submission.received` và `submission.graded`; tab **Connections** có kết nối `Analytics.Worker-dtc241200007`.

![B7 - BT4 Analytics.Worker trong Docker Compose và Bindings trên RabbitMQ](anh/B7.png)

---

## 7. Danh mục ảnh minh chứng (`Bai8\anh\`)

| Tên ảnh | Bước / Phần | Nội dung bắt buộc trong ảnh |
| :--- | :--- | :--- |
| `B1.png` | Bước O3 | 2 terminal đang `dotnet run` (`BackendWorker`, `WebApi`) + phản hồi Ca 4 (`200`, `"student":"dtc241200007"`) |
| `B2.png` | Bước O8 | Terminal `docker compose ps` thấy 2 container `opsdemo-dtc241200007-*` `(healthy)` + phản hồi Ca 3 có `"runMode":"docker-compose"` |
| `B3.png` | Bước O9 | Phản hồi Ca 6 (`200`, `elapsedMs > 1000`) + terminal `docker compose logs -f webapi` có `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc241200007]` |
| `B4.png` | Bước E5 | Terminal `docker compose ps` trong `EduSubmitCompose` thấy các container `edusubmit-dtc241200007-*`, 3 `(healthy)` và cột `PORTS` |
| `B5.png` | Bước E6 | Terminal `docker compose run --rm realtime-client` nhận điểm + trình duyệt tab **Connections** mang MSSV `dtc241200007`, góc phải `rabbit@rmq-dtc241200007` |
| `B6.png` | Bước E7 | VS Code: `EduSubmitCompose/requests.http` bên trái, phản hồi Ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc241200007"`) bên phải |
| `B7.png` | Phần 5 (BT3/BT4) | Trang quản trị tab **Exchanges** → `edusubmit.submission.events` → **Bindings** có hàng đợi `edusubmit.analytics.submission-events` + log `analytics-worker` |
| `PT1a.png` | Phần 4 – PT1 | Phản hồi Ca 13 (không có `Idempotency-Key`) và danh sách task Ca 16 (2 task trùng cùng `jobId`) |
| `PT1b.png` | Phần 4 – PT1 | Phản hồi Ca 15 (có `Idempotency-Key: dtc241200007-bai-01`, `replay: true`) và danh sách task Ca 16 (chỉ 1 task cho job mới) |
| `PT2a.png` | Phần 4 – PT2 | Terminal `realtime-client` quá giờ 15s + tab **Queues** hàng `edusubmit.grading.jobs` (`Ready = 3`, `Consumers = 0`) |
| `PT2b.png` | Phần 4 – PT2 | Log `grading-worker` sau khi `start` lại chấm lần lượt các bài tồn (mã bài nộp, giờ) |
| `PT3a.png` | Phần 4 – PT3 | Phản hồi Ca 9 (`503 Failed`), Ca 1 (`200 Healthy`) và bảng `docker compose ps` khi `rabbitmq` dừng |
| `PT3b.png` | Phần 4 – PT3 | Bài nộp mới thành công sau khi bật lại RabbitMQ 25–30 giây |
| `PT4.png` | Phần 4 – PT4 | Dòng sửa tạm `RabbitMq__HostName: localhost` trong `compose.yaml` + `docker compose ps -a` + `docker compose logs grading-worker` |

### Hình ảnh minh chứng B1–B6

![B1 - OpsDemo chạy tay 2 terminal và phản hồi Ca 4](anh/B1.png)
![B2 - OpsDemo Docker Compose 2 container healthy và Ca 3 docker-compose](anh/B2.png)
![B3 - OpsDemo Retry thành công Ca 6 và log Thu lai lan 1, lan 2](anh/B3.png)
![B4 - EduSubmitCompose docker compose ps các container healthy](anh/B4.png)
![B5 - EduSubmitCompose realtime-client nhận điểm và RabbitMQ Connections](anh/B5.png)
![B6 - EduSubmitCompose kiểm thử requests.http phản hồi Ca 5 Graded](anh/B6.png)
