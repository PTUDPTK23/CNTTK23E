# Bài 8 – Vận hành hệ thống phân tán với Docker và Docker Compose

## 1. Thông tin sinh viên & môi trường thực hiện

- **Họ và tên:** Nguyễn Duy Trường
- **MSSV:** `dtc245200120` (4 số cuối `0120` → mã job / mã bài nộp bắt đầu từ `12001`)
- **Học phần:** Phát triển ứng dụng phân tán – TS. Dương Thu Mây
- **Nhánh Git:** `bai8-dtc245200120`
- **Thư mục bài làm:** `Nguyễn Duy Trường - dtc245200120/Bai8/`
- **Tiêu đề Pull Request:** `Bai8 - dtc245200120 - Nguyễn Duy Trường`
- **Môi trường thực hiện thực tế:**
  - Hệ điều hành: Windows 11 (`1920×1080`)
  - .NET SDK: `10.0.403`
  - Docker Engine / Client: `29.9.1` (Docker Desktop `4.96.0`)
  - Docker Compose: `v5.6.0`
  - Image nền: `mcr.microsoft.com/dotnet/sdk:10.0` (`1.3GB`), `mcr.microsoft.com/dotnet/aspnet:10.0` (`342MB`), `mcr.microsoft.com/dotnet/runtime:10.0` (`301MB`), `rabbitmq:3-management` (`392MB`, RabbitMQ `3.13.7` / Erlang `26.2.5.16`)
  - Gói NuGet bổ sung: `Microsoft.Extensions.Http.Resilience` `11.1.0` (OpsDemo `WebApi`), `RabbitMQ.Client` `7.2.2`, `Microsoft.AspNetCore.SignalR.Client` `10.0.15` (EduSubmitCompose)

> **Lưu ý xung đột cổng trước khi chạy:** Dịch vụ Windows `RabbitMQ` (từ Bài 6–7) đang chiếm cổng `5672` và `15672` nên đã dừng tạm ứng dụng bằng `rabbitmqctl.bat stop_app` để giải phóng cổng sạch cho Docker Compose `edusubmit-dtc245200120-rabbitmq-1`.

---

## 2. Kiến trúc hệ thống

### 2.1. Phần 1 — `OpsDemo`

```text
                       Mạng nội bộ opsdemo-dtc245200120_default
┌──────────────┐      ┌──────────────────────────┐      ┌──────────────────────────┐
│ requests.http│─────▶│         webapi           │─────▶│      backendworker       │
│  (VS Code)   │:5000 │     cổng trong: 8080     │ HTTP │     cổng trong: 8080     │
└──────────────┘      │  /health  /health/ready  │      │  /health  /api/work      │
                      │  /api/config /api/status │      │  /api/tasks /admin/fault │
                      │  /api/jobs               │      │  + DemoWorkerService (5s)│
                      └──────────────────────────┘      └──────────────────────────┘
                         timeout 2s · retry ×3            máy thật :5100 → :8080
                         backoff exponential + jitter
```

| Dịch vụ | Vai trò | Cổng trong container | Cổng máy thật |
| --- | --- | --- | --- |
| `webapi` | API cửa ngõ, cấu hình phân lớp, health check hai mức, gọi Backend có timeout/retry/jitter, sinh `jobId` | `8080` | `5000` (`5000:8080`) |
| `backendworker` | API backend giả lập công tắc lỗi (`/admin/fault`), lưu task & `Idempotency-Key`, `DemoWorkerService` chạy nền mỗi 5s và dừng êm bằng `StopAsync` | `8080` | `5100` (`5100:8080`) |

### 2.2. Phần 2 — `EduSubmitCompose` (đóng gói từ EduSubmit Bài 7.3)

```text
                         Mạng nội bộ edusubmit-dtc245200120_default
┌──────────────────┐  POST :8080   ┌──────────────────┐    job     ┌──────────────────┐
│ realtime-client  │──────────────▶│  submission-api  │───────────▶│     rabbitmq     │
│ (profile client) │               │ cổng trong: 8080 │            │   :5672 :15672   │
└──────────────────┘               └──────────────────┘            │ rmq-dtc245200120 │
         ▲                           máy thật :5200                └────────┬─────────┘
         │ SignalR                                                    ┌─────┴──────┐
         │ SubmissionGraded                                           ▼            ▼
┌────────┴─────────┐                                        ┌──────────────┐ ┌──────────────────┐
│ notification-api │◀────── event submission.graded ────────│grading-worker│ │ (queue bền vững  │
│ cổng trong: 8080 │        (qua exchange topic)            │ (không cổng) │ │  durable: true)  │
└──────────────────┘                                        └──────────────┘ └──────────────────┘
  máy thật :5300
```

**Luồng dữ liệu:**
1. `realtime-client` mở kết nối SignalR tới `http://notification-api:8080/hubs/submissions`.
2. `realtime-client` gọi `POST http://submission-api:8080/api/submissions` → nhận `HTTP 202` kèm `submissionId` (bắt đầu từ `12001`) và `status: "Processing"`.
3. `submission-api` đẩy job vào queue bền `edusubmit.grading.jobs` và phát sự kiện `submission.received` lên exchange topic `edusubmit.submission.events`.
4. `grading-worker` nhận job, chấm điểm (trễ giả lập 2s), phát sự kiện `submission.graded` trước rồi mới gọi `BasicAckAsync`.
5. `notification-api` nhận `submission.graded` từ queue bền `edusubmit.notifications.submission-graded`, lưu vào `NotificationStore`, đẩy thông báo SignalR tới đúng nhóm `submission:{id}` và ACK.

| Dịch vụ | Image chạy | Cổng trong container | Cổng máy thật | HEALTHCHECK |
| --- | --- | --- | --- | --- |
| `rabbitmq` | `rabbitmq:3-management` | `5672`, `15672` | `5672`, `15672` | `rabbitmq-diagnostics -q check_port_connectivity` |
| `submission-api` | `aspnet:10.0` | `8080` | `5200` (`5200:8080`) | `dotnet Submission.Api.dll --health` |
| `notification-api` | `aspnet:10.0` | `8080` | `5300` (`5300:8080`) | `dotnet Notification.Api.dll --health` |
| `grading-worker` | `runtime:10.0` | _(không mở cổng)_ | _(không ánh xạ)_ | _(không có HTTP)_ |
| `realtime-client` | `runtime:10.0` | _(chạy rồi thoát)_ | _(profile `client`)_ | _(không có HTTP)_ |

---

## 3. Hướng dẫn chạy

### 3.1. `OpsDemo`

```powershell
cd "Nguyễn Duy Trường - dtc245200120\Bai8\OpsDemo"

# Build & khởi động cả hệ thống
docker compose build
docker compose up -d --build

# Quan sát trạng thái, log, tài nguyên
docker compose ps
docker compose ps -a
docker compose logs -f webapi
docker compose logs -f backendworker
docker stats --no-stream

# Kiểm thử dừng êm và dừng đột ngột
docker compose stop backendworker
docker compose start backendworker
docker compose kill backendworker

# Giải phóng tài nguyên
docker compose down
```

### 3.2. `EduSubmitCompose`

```powershell
cd "Nguyễn Duy Trường - dtc245200120\Bai8\EduSubmitCompose"

# Build các dịch vụ chính (và client theo profile)
docker compose build
docker compose --profile client build realtime-client

# Khởi động 4 dịch vụ chính
docker compose up -d
docker compose ps
docker compose ps -a

# Chạy máy khách nộp bài + nhận điểm SignalR
docker compose run --rm realtime-client

# Chạy máy khách không tự khởi động dependency (phục vụ PT2)
docker compose run --rm --no-deps realtime-client

# Xem log
docker compose logs grading-worker notification-api
docker compose logs -f

# Dừng / bật từng dịch vụ và tắt toàn bộ
docker compose stop grading-worker
docker compose start grading-worker
docker compose stop rabbitmq
docker compose start rabbitmq
docker compose down
```

Trang quản trị RabbitMQ Management UI: `http://localhost:15672` (tài khoản `guest` / `guest`).

---

## 4. Kết quả vận hành OpsDemo & Bảng phá thử bắt buộc

### 4.1. Cấu hình phân lớp (OpsDemo — Bước 2)

Trong `OpsDemo/src/WebApi/Program.cs`, cấu hình nạp theo thứ tự **nguồn nạp sau ghi đè nguồn nạp trước**: `appsettings.json` → `appsettings.Development.json` → biến môi trường tiền tố `DEMO_` (`AddEnvironmentVariables("DEMO_")`) → tham số dòng lệnh (`AddCommandLine(args)`).

| Lần chạy | Nguồn ưu tiên thắng | JSON thực tế `GET http://localhost:5000/api/config` |
| --- | --- | --- |
| 1 (`Production`) | `appsettings.json` | `{"student":"dtc245200120","runMode":"appsettings.json","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":16368}` |
| 2 (`Development`) | `appsettings.Development.json` | `{"student":"dtc245200120","runMode":"appsettings.Development.json","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":14192}` |
| 3 (`DEMO_RunMode=bien-moi-truong`) | Biến môi trường `DEMO_` | `{"student":"dtc245200120","runMode":"bien-moi-truong","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":964}` |
| 4 (`DEMO_RunMode=bien-moi-truong` + `--RunMode=dong-lenh`) | Dòng lệnh `--RunMode` | `{"student":"dtc245200120","runMode":"dong-lenh","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":23572}` |

Thứ tự ưu tiên: **Dòng lệnh (`--RunMode`) > Biến môi trường (`DEMO_RunMode`) > `appsettings.Development.json` > `appsettings.json`**.

### 4.2. Health check hai mức (OpsDemo — Bước 5)

| Thời điểm | `GET :5000/health` (Liveness) | `GET :5000/health/ready` (Readiness) | `GET :5000/api/status` | Trạng thái `webapi` |
| --- | --- | --- | --- | --- |
| Bình thường | `200 Healthy` | `200 Healthy` | `200` (`elapsedMs: 26`) | `Up (healthy)` |
| Sau `docker compose stop backendworker` | `200 Healthy` | `503 Unhealthy` | `503` (`elapsedMs: 5963`, `Name or service not known (backendworker:8080)`) | `Up 23 seconds (healthy)` |

### 4.3. Timeout và Retry (OpsDemo — Bước 6)

Cấu hình `AddStandardResilienceHandler` (không đặt `HttpClient.Timeout = 5s`): `AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3`, `BackoffType = Exponential`, `Delay = 1s`, `UseJitter = true`.

| Ca thử | Công tắc lỗi Backend | Kết quả `/api/status` | Log thực tế trên `webapi` |
| --- | --- | --- | --- |
| 5–6 | `fail` × 2 | `200 OK`, `elapsedMs: 1623` | `[dtc245200120] Thu lai lan 1 sau 1093 ms. Ly do: HTTP 503`; `Thu lai lan 2 sau 520 ms. Ly do: HTTP 503` |
| 7–8 | `slow` 3000 ms × 1 | `200 OK`, `elapsedMs: 3299` | `[dtc245200120] Thu lai lan 1 sau 1167 ms. Ly do: TimeoutRejectedException` |
| 9–10 | `fail` × 10 | `503 Service Unavailable`, `elapsedMs: 3639` | `Thu lai lan 1 sau 107 ms`; `lan 2 sau 1416 ms`; `lan 3 sau 2101 ms` (`da thu toi da 4 lan`) |

### 4.4. Graceful Shutdown & `docker stats` (OpsDemo — Bước 8)

| Thao tác | Tín hiệu | `StopAsync` chạy? | Mã thoát | Log thực tế |
| --- | --- | --- | --- | --- |
| `docker compose stop backendworker` | `SIGTERM` (chờ tối đa `stop_grace_period: 10s`) | Có | `Exited (0)` | `Application is shutting down...` → `[dtc245200120] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 3 task. Tam biet!` |
| `docker compose kill backendworker` | `SIGKILL` ngay lập tức | Không | `Exited (137)` (`128+9`) | Không có dòng `Tam biet!` |

```text
NAME                                   CPU %     MEM USAGE / LIMIT     NET I/O
opsdemo-dtc245200120-webapi-1          14.36%    34.68MiB / 7.649GiB   5.07kB / 4.89kB
opsdemo-dtc245200120-backendworker-1   0.06%     15.43MiB / 7.649GiB   872B / 126B
```

### 4.5. Bảng phá thử bắt buộc (PT1 – PT4)

_(Tất cả dự đoán đều được ghi vào README trước khi thực hiện thí nghiệm tương ứng.)_

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Ảnh minh chứng | Giải thích nguyên nhân |
| --- | --- | --- | --- | --- | --- |
| **PT1** | OpsDemo `lose-reply`: POST không khóa (PT1a) rồi có `Idempotency-Key` (PT1b) | Khi không có `Idempotency-Key` (PT1a), Backend xử lý xong task nhưng trả 500 giả lập mất phản hồi nên WebApi retry POST và tạo thành 2 task trùng cùng một mã job (`12001`). Khi có `Idempotency-Key` (PT1b), lần retry sẽ khớp khóa cũ và trả lại kết quả cũ (`replay: true`), chỉ có 1 task được tạo cho mã job `12002`. | **Đúng dự đoán.** Trước thí nghiệm: `0` task. **PT1a** (không khóa, `job=12001`): Backend tạo `task #1`, trả `500` → WebApi retry sau `1327 ms` → Backend tạo thêm `task #2` trùng `jobId: 12001` (`count: 2`). **PT1b** (khóa `dtc245200120-bai-01`, `job=12002`): Backend tạo `task #3`, trả `500` → WebApi retry sau `1130 ms` → Backend log `TRUNG KHOA - tra lai ket qua cu`, trả `replay: true`, tổng `count: 3` (không có `task #4`). | ![](anh/PT1a.png) ![](anh/PT1b.png) | **Bỏ sót khi gửi (send-omission):** server đã xử lý xong nhưng phản hồi bị mất nên client không biết kết quả. Do `POST` không mặc định lũy đẳng, retry của WebApi tạo dữ liệu trùng. `Idempotency-Key` lưu kết quả trong `ConcurrentDictionary`; khi khóa cũ lặp lại, Backend trả kết quả cũ thay vì tạo task mới. **Giới hạn:** lưu khóa trong RAM sẽ mất nếu container khởi động lại (hệ thống thật cần bảng CSDL có ràng buộc `UNIQUE`). |
| **PT2** | Dừng `grading-worker`, nộp 3 bài (`--no-deps`), rồi start lại | Dự đoán: API vẫn nhận bài và trả `202 Processing` dù Worker đã dừng; `realtime-client` chạy với `--no-deps` sẽ hết thời gian chờ 15 giây (không nhận được điểm). Ba bài nằm chờ trong hàng đợi bền `edusubmit.grading.jobs` (`Ready = 3`, `Consumers = 0`). Khi bật lại `grading-worker`, nó sẽ tiêu thụ và chấm đủ 3 bài theo đúng thứ tự FIFO. | **Đúng dự đoán.** `realtime-client --no-deps` nộp bài `12002` và hết giờ chờ 15 giây (`Qua thoi gian cho thong bao SubmissionGraded.`). Hai lệnh `POST` tiếp theo tạo `12003` và `12004`, đều trả `202 Processing`. Hàng đợi bền `edusubmit.grading.jobs` (`D`) tích lũy `Ready = 3`, `Unacked = 0`, `Total = 3`. Khi `docker compose start grading-worker`, worker chấm đủ 3 bài theo đúng thứ tự: `12002` (`02:28:51`), `12003` (`02:28:53`), `12004` (`02:28:55`), đều `score=8`. | ![](anh/PT2a.png) ![](anh/PT2b.png) | **Lỗi một phần:** Worker dừng nhưng API, RabbitMQ và Notification.Api vẫn hoạt động. Bắt buộc dùng `--no-deps` khi chạy `realtime-client`, nếu không Compose tự bật lại `grading-worker` do `depends_on`. Hàng đợi `durable: true` (`D`) kết hợp `Persistent = true` trên thông điệp giữ lại 3 job khi worker vắng mặt (lưu ý: riêng cờ `durable` của queue không tự bảo đảm tin tồn tại qua mọi sự cố nếu thiếu `Persistent = true` và publisher confirms). |
| **PT3** | Dừng `rabbitmq`: ca 9 và ca 1; start lại, nộp bài mới | Dự đoán: Khi `rabbitmq` dừng, `POST /api/submissions` (ca 9) ở bản cơ bản sẽ trả `HTTP 500` do không kết nối được RabbitMQ, nhưng `GET /health` (ca 1) vẫn trả `200 Healthy` vì chỉ kiểm tra tiến trình còn sống (health nông). Bài nộp lỗi sẽ bị kẹt trạng thái `Processing` trong bộ nhớ `Submission.Api`. Khi bật lại `rabbitmq`, `Grading.Worker` và `Notification.Api` tự khôi phục kết nối nhờ `RabbitMQ.Client`, bài nộp mới sẽ chấm và trả điểm qua SignalR thành công. | **Đúng dự đoán.** Khi dừng `rabbitmq`: ca 9 `POST` trả `HTTP 500` sau `4046 ms`; ca 1 `GET :5200/health` vẫn trả `200 Healthy`; cả 3 container .NET vẫn `Up` (`submission-api` và `notification-api` vẫn `healthy`). Bài lỗi `12005` kẹt mãi ở `"status":"Processing"`. Sau `docker compose start rabbitmq`, RabbitMQ đạt `healthy` sau `12.2 s` (tổng thời gian chờ tự kết nối lại `18.2 s`), hai kết nối `Notification.Api-dtc245200120` (`48808`) và `Grading.Worker-dtc245200120` (`45406`) tự nối lại, bài mới `12006` chấm và nhận `score=8` qua SignalR sau 2 giây. | ![](anh/PT3a.png) ![](anh/PT3b.png) | **Điểm phụ thuộc chung:** RabbitMQ dừng làm toàn bộ luồng nộp–chấm–báo ngừng dù 3 tiến trình .NET vẫn `Up`. `/health` là liveness nông nên không phản ánh khả năng làm nghiệp vụ — *"healthy không đồng nghĩa làm được việc"*. Trong bản cơ bản, `Submission.Api` ghi `Processing` trước khi publish và không bắt ngoại lệ nên bài `12005` bị kẹt mãi. `RabbitMQ.Client` bật sẵn `AutorecoveringConnection` nên hai worker tự nối lại sau khi broker hồi phục. |
| **PT4** | `RabbitMq__HostName: localhost` cho `grading-worker` | Dự đoán: Trong container `grading-worker`, `localhost` trỏ tới loopback `127.0.0.1` của chính container đó (không có RabbitMQ đang chạy trong container này). Do lỗi xảy ra ngay lần kết nối đầu tiên lúc khởi động và không có cơ chế retry/try-catch, `grading-worker` sẽ ném `BrokerUnreachableException` (`Connection refused` tới `127.0.0.1:5672`) và thoát với trạng thái `Exited`. | **Đúng dự đoán.** `edusubmit-dtc245200120-grading-worker-1` thoát với **`Exited (139)`**. Log ghi: `BrokerUnreachableException: None of the specified endpoints were reachable` → `ConnectFailureException: Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, cả 4 container chạy lại bình thường (3 healthy) và bài `12007` được chấm `score=8`. | ![](anh/PT4.png) | Mỗi container có namespace mạng riêng nên `localhost` bên trong `grading-worker` là chính nó, còn RabbitMQ chạy ở container khác. Docker Compose cung cấp DNS nội bộ phân giải tên service `rabbitmq` sang IP container broker. Khác với PT3 (mất kết nối lúc **đang chạy** → thư viện tự khôi phục), PT4 lỗi ngay lần kết nối **đầu tiên** nên ngoại lệ không được bắt làm tiến trình sập và container `Exited (139)`. |

---

## 5. Trả lời đầy đủ ba câu hỏi bắt buộc của giảng viên

### Câu 1: Image và container khác nhau như thế nào?

- **Khái niệm:**
  - **Image** là bản thiết kế tĩnh, chỉ đọc (read-only) gồm mã đã biên dịch, runtime (.NET 10), thư viện phụ thuộc và cấu hình khởi chạy. Trong lập trình hướng đối tượng, image giống như **lớp (`class`)**.
  - **Container** là một thực thể đang chạy (hoặc đã dừng) được tạo ra từ image, có tiến trình riêng (`PID=1`), hệ thống tệp riêng, không gian mạng và biến môi trường riêng. Container giống như **đối tượng (`new`)**.
- **Quan hệ `Dockerfile → Image → Container`:** `Dockerfile` là công thức dạng văn bản; `docker build` đọc `Dockerfile` để tạo ra `Image`; `docker run` / `docker compose up` khởi tạo một hoặc nhiều `Container` từ `Image` đó.
- **Vì sao một image tạo được nhiều container:** Vì image bất biến (chỉ đọc), Docker chỉ gắn thêm một lớp ghi mỏng riêng (writable layer) cho từng container nên có thể nhân bản hàng loạt worker từ cùng một image mà không tốn dung lượng nhân đôi.
- **Vì sao sửa code rồi chỉ `docker compose restart` vẫn chạy code cũ:** `restart` chỉ tắt và bật lại **container cũ** (vẫn gắn với **image cũ**). Muốn chạy code mới bắt buộc phải build lại image rồi tạo lại container bằng `docker compose up -d --build`.

**Kết quả thật `docker images` trên máy `dtc245200120`:**

```text
REPOSITORY:TAG                                   IMAGE ID       SIZE
edusubmit-dtc245200120-submission-api:latest     3254b4c433be   342MB
edusubmit-dtc245200120-notification-api:latest   2169821212d6   342MB
edusubmit-dtc245200120-grading-worker:latest     934ffe8599b1   302MB
edusubmit-dtc245200120-realtime-client:latest    2af47f2b5eb6   303MB
opsdemo-dtc245200120-webapi:latest               bf6787b9df43   343MB
opsdemo-dtc245200120-backendworker:latest        38a08cab779e   342MB
mcr.microsoft.com/dotnet/sdk:10.0                20ea3ff66cb4   1.3GB
mcr.microsoft.com/dotnet/aspnet:10.0             482bca7e7729   342MB
mcr.microsoft.com/dotnet/runtime:10.0            5248d1fe87c7   301MB
rabbitmq:3-management                            e582c0bc7766   392MB
```

**Kết quả thật `docker compose ps` trên máy `dtc245200120` (`EduSubmitCompose`):**

```text
NAME                                        IMAGE                                     COMMAND                  SERVICE            CREATED              STATUS                        PORTS
edusubmit-dtc245200120-grading-worker-1     edusubmit-dtc245200120-grading-worker     "dotnet Grading.Work…"   grading-worker     About a minute ago   Up About a minute
edusubmit-dtc245200120-notification-api-1   edusubmit-dtc245200120-notification-api   "dotnet Notification…"   notification-api   About a minute ago   Up About a minute (healthy)   0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200120-rabbitmq-1           rabbitmq:3-management                     "docker-entrypoint.s…"   rabbitmq           16 minutes ago       Up About a minute (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc245200120-submission-api-1     edusubmit-dtc245200120-submission-api     "dotnet Submission.A…"   submission-api     About a minute ago   Up About a minute (healthy)   0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```

**Phân tích thực tế:** Nhờ Dockerfile nhiều giai đoạn, image build dùng `sdk:10.0` (`1.3GB`) nhưng image chạy thật của hai API (`submission-api`, `notification-api`, `opsdemo-webapi`, `opsdemo-backendworker`) chỉ khoảng `342–343MB` (nhỏ hơn ~3,8 lần); còn `grading-worker` (`302MB`) và `realtime-client` (`303MB`) dùng `runtime:10.0` (`301MB`) không mang theo ASP.NET hay trình biên dịch. Bốn container `edusubmit-dtc245200120-*` đang chạy song song, 3 container có `HEALTHCHECK` đạt `(healthy)` và ánh xạ cổng `5200/5300/5672/15672`, riêng `grading-worker` không mở cổng.

---

### Câu 2: Vì sao `RabbitMq__HostName` phải là `rabbitmq` thay vì `localhost`?

- **Nguyên nhân kỹ thuật (Network Namespace):** Mỗi container có một không gian tên mạng riêng biệt với địa chỉ loopback `127.0.0.1` (`localhost`) chỉ trỏ vào **chính container đó**. Container `grading-worker` không cài và không chạy RabbitMQ bên trong nó.
- **Cơ chế DNS của Docker Compose:** Tất cả service trong cùng tệp `compose.yaml` tham gia chung mạng cầu nối `edusubmit-dtc245200120_default`. Docker cung cấp DNS nội bộ tự động phân giải **tên service** (`rabbitmq`) thành IP nội bộ của container `edusubmit-dtc245200120-rabbitmq-1` trên cổng `5672`.
- **Phân biệt máy thật vs container:**
  - Từ **máy thật** (trình duyệt, `requests.http`): gọi `localhost:5200`, `localhost:5300`, `localhost:15672` (đi qua cổng ánh xạ `ports`).
  - Giữa **các container**: gọi `<tên-service>:<cổng-trong>` (`rabbitmq:5672`, `http://submission-api:8080`, `http://notification-api:8080`), không đi qua cổng máy thật.
- **Minh chứng thực tế (`![](anh/PT4.png)`):** Khi sửa tạm `grading-worker` thành `RabbitMq__HostName: localhost`, container `edusubmit-dtc245200120-grading-worker-1` thoát với mã lỗi **`Exited (139)`** và log ném ngoại lệ:

```text
Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable
 ---> System.AggregateException: One or more errors occurred. (Connection failed, host 127.0.0.1:5672)
 ---> RabbitMQ.Client.Exceptions.ConnectFailureException: Connection failed, host 127.0.0.1:5672
 ---> System.Net.Sockets.SocketException (111): Connection refused
```

- **Khôi phục & kết luận:** Khi đổi lại `RabbitMq__HostName: rabbitmq` và chạy `docker compose up -d`, DNS phân giải đúng container broker, worker kết nối thành công và bài `12007` được chấm `score=8` qua SignalR sau 2 giây.

---

### Câu 3: Vì sao ở PT1 một job lại thành hai task? Idempotency-Key giải quyết thế nào?

- **Dạng lỗi theo Tanenbaum:** Đây là lỗi **bỏ sót khi gửi (send-omission)** — máy chủ đã nhận yêu cầu, đã xử lý và lưu dữ liệu thành công, nhưng phản hồi gửi về client bị mất (hoặc giả lập trả `500`).
- **Diễn biến tạo trùng:** Client (`WebApi`) không phân biệt được giữa *bỏ sót khi nhận* (server chưa làm gì) và *bỏ sót khi gửi* (server đã làm xong). Vì chính sách resilience cấu hình retry khi gặp HTTP `5xx`, `WebApi` tự động gửi lại `POST /api/tasks`. Do phương thức **`POST` không mặc định lũy đẳng (idempotent)**, mỗi lần gọi lại sẽ tạo thêm một bản ghi mới.
- **Số liệu thật ở PT1a (không có `Idempotency-Key` — ![](anh/PT1a.png)):**
  - Số task trước thí nghiệm: `0`.
  - Backend nhận `job=12001`, `key=(khong co)` → tạo **`task #1`**, sau đó giả lập mất phản hồi (`Da xu ly task #1 nhung GIA LAP MAT PHAN HOI (tra 500)`).
  - WebApi log: `[dtc245200120] Thu lai lan 1 sau 1327 ms. Ly do: HTTP 500`.
  - Backend nhận lại `job=12001`, `key=(khong co)` → tạo thêm **`task #2`** trùng `jobId: 12001`.
  - Kết quả `GET /api/tasks`: **`count: 2`** (`taskNo: 1` và `taskNo: 2` đều có `jobId: 12001`).
- **Cơ chế giải quyết bằng `Idempotency-Key` ở PT1b (![](anh/PT1b.png)):**
  - Client gửi kèm header `Idempotency-Key: dtc245200120-bai-01`.
  - Backend duy trì kho khóa `ConcurrentDictionary<string, BackendTaskResult>`.
  - Lần đầu: chưa thấy khóa → tạo **`task #3`** (`job=12002`), **lưu khóa kèm kết quả** vào kho, rồi giả lập trả `500`.
  - WebApi retry sau `1130 ms` kèm đúng header `Idempotency-Key: dtc245200120-bai-01`.
  - Lần retry: thấy khóa đã tồn tại → log **`TRUNG KHOA - tra lai ket qua cu`**, **không tạo `task #4`**, trả lại `task #3` với `"replay": true`.
  - Kết quả `GET /api/tasks`: **`count: 3`** (2 task trùng của PT1a + đúng 1 task của PT1b).
- **Giới hạn & hướng sản xuất:** Kho khóa trong RAM (`ConcurrentDictionary`) sẽ mất sạch nếu container `backendworker` khởi động lại; trong hệ thống thật cần lưu khóa vào bảng CSDL có ràng buộc `UNIQUE` và chính sách dọn dẹp theo thời hạn (ví dụ 24 giờ). Ngoài ra, `chính xác một lần (exactly-once)` thực tế đạt được bằng công thức: *gửi lại (at-least-once) + máy chủ lũy đẳng*.

---

## 6. Giải thích bổ sung

- **Liveness (`/health`) và Readiness (`/health/ready`):** Liveness kiểm tra tiến trình còn sống hay không (sai thì khởi động lại container). Readiness kiểm tra dịch vụ có sẵn sàng xử lý nghiệp vụ và kết nối phụ thuộc hay không (sai thì tạm ngưng định tuyến lưu lượng nhưng không restart vô ích).
- **Vì sao retry cần backoff và jitter:** Exponential backoff (`1s → 2s → 4s`) cho dịch vụ đang quá tải thời gian hồi phục thay vì bị dồn dập. Jitter (nhiễu ngẫu nhiên — như log thực tế `1093 ms`, `520 ms`, `107 ms`, `1416 ms`, `2101 ms`) phá vỡ sự đồng bộ giữa nhiều client, tránh hiệu ứng *thundering herd* cùng retry một lúc làm sập hệ thống.
- **`AttemptTimeout` và `TotalRequestTimeout`:** `AttemptTimeout` (`2s`) giới hạn thời gian chờ tối đa của **một lần thử** (ví dụ `slow 3000 ms` bị ngắt sau 2s và retry). `TotalRequestTimeout` (`15s`) giới hạn **cả chuỗi** gồm lần đầu + toàn bộ các lần retry. Không đặt `HttpClient.Timeout = 5s` vì nó bao trùm và cắt ngang chuỗi retry.
- **Vì sao cần Graceful Shutdown:** Khi nhận `SIGTERM` (`docker stop`), `StopAsync` cho phép worker hoàn thành nốt các task đang dở (`xu ly not ... task`) và đóng kết nối sạch sẽ (`Exited (0)`), tránh mất/hỏng dữ liệu như khi bị `SIGKILL` (`Exited (137)`).
- **Vì sao Docker Compose chưa thay thế Kubernetes:** Compose giải quyết rất tốt việc đóng gói, DNS nội bộ, health dependency và chạy đồng nhất trên **một máy** (phát triển/kiểm thử). Khi lên sản xuất trên **nhiều máy chủ**, cần Kubernetes để tự lập lịch phân tán, tự chuyển container khi máy chủ hỏng, rolling update không gián đoạn và tự co giãn (autoscaling) theo tải.
- **Vai trò `check_port_connectivity` so với `ping`:** `rabbitmq-diagnostics ping` chỉ kiểm tra tiến trình Erlang còn sống, chưa bảo đảm cổng AMQP `5672` đã mở nhận kết nối (dễ khiến worker sập khi mới lên). `check_port_connectivity` xác minh thực sự có thể kết nối TCP vào cổng `5672`, nên `depends_on: service_healthy` đáng tin cậy hơn.

---

## 7. Bài tập điểm cộng — BT3 (Retry kết nối RabbitMQ & HTTP 503)

**Các cải tiến đã thực hiện trên `EduSubmitCompose` (giữ nguyên toàn bộ ảnh PT3/PT4 bản cơ bản ở mục 4.5):**
1. Bổ sung hàm `ConnectWithRetryAsync` thử kết nối RabbitMQ tối đa **6 lần** với exponential backoff `1–2–4–8s` + jitter ngẫu nhiên trong `Grading.Worker/Program.cs` và `Notification.Api/Program.cs`, ghi rõ số lần thử và MSSV `[dtc245200120]`.
2. Thêm `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker` trong `compose.yaml`.
3. Trong `Submission.Api/Program.cs`: bổ sung `MarkFailed(submissionId)`, bắt lỗi khi publish vào RabbitMQ để cập nhật trạng thái thành `"Failed"`, gắn header `Retry-After: 5` và trả **`HTTP 503 Service Unavailable`** kèm `retryAfterSeconds: 5` thay vì `HTTP 500`.

**Phân biệt rõ phiên bản trước và sau BT3:**
- **Trước BT3 (bản cơ bản, PT3a):** RabbitMQ dừng → `POST /api/submissions` trả **`HTTP 500`**, bài `12005` kẹt mãi ở `"Processing"`.
- **Sau BT3 (BT3b):** RabbitMQ dừng → `POST /api/submissions` trả **`HTTP 503`** + header `Retry-After: 5` + `"retryAfterSeconds": 5`, bài `12001` được cập nhật rõ ràng sang **`"status": "Failed"`**.

**Vì sao HTTP `503` phù hợp hơn HTTP `500` khi dịch vụ phụ thuộc tạm thời không sẵn sàng?**
HTTP `500 Internal Server Error` mang ngữ nghĩa là lỗi logic hoặc lỗi chương trình bên trong máy chủ, khiến các client, API gateway và hệ thống giám sát thường không biết có nên thử lại hay báo động lỗi mã nguồn. Ngược lại, HTTP `503 Service Unavailable` diễn đạt chính xác rằng ứng dụng vẫn đúng và còn sống nhưng một dịch vụ phụ thuộc (ở đây là RabbitMQ) đang tạm thời không sẵn sàng. Khi đi kèm header `Retry-After: 5` và trường `retryAfterSeconds: 5`, máy khách có thể áp dụng chiến lược retry có giãn cách đúng đắn thay vì spam yêu cầu liên tục hoặc bỏ cuộc sai thời điểm. Đồng thời, việc chuyển trạng thái bài nộp sang `Failed` giúp loại bỏ hoàn toàn lỗi im lặng (bài kẹt mãi ở `Processing`), giúp sinh viên và người vận hành nhận biết rõ ràng để gửi lại sau khi hạ tầng hồi phục.

**Minh chứng BT3 thực tế:**
- **`BT3a_RetryKetNoi.png`** (![](anh/BT3a_RetryKetNoi.png)): Log `grading-worker` thử lại lần 1/6 (`1.5 s`), 2/6 (`2.2 s`), 3/6 (`4.9 s`), 4/6 (`8.4 s`) và **kết nối thành công ở lần thứ 5**.
- **`BT3b_HTTP503.png`** (![](anh/BT3b_HTTP503.png)): `POST :5200/api/submissions` trả **`HTTP 503 Service Unavailable | Retry-After: 5`** (`retryAfterSeconds: 5`, `status: "Failed"`), `GET :5200/api/submissions/12001` trả `{"submissionId":12001,"status":"Failed"}`, `GET :5200/health` vẫn `200 Healthy`.
- **`BT3c_KhoiPhuc.png`** (![](anh/BT3c_KhoiPhuc.png)): Sau khi bật lại RabbitMQ, `docker compose run --rm realtime-client` nộp bài `12002` và nhận `score=8` qua SignalR sau 2 giây.

---

## 8. Bảng kiểm tra ảnh và kết quả

| # | Tệp ảnh | Nội dung chính | Dấu hiệu MSSV `dtc245200120` | Tình trạng |
| --- | --- | --- | --- | --- |
| 1 | `anh/B1.png` | OpsDemo 2 cửa sổ PowerShell (`:5100`, `:5000`) + VS Code ca 4 `GET /api/status` trả `200` | `"student": "dtc245200120"`, đường dẫn, log `[dtc245200120]` | Đạt (đã kiểm tra) |
| 2 | `anh/B2.png` | `docker compose ps` 2 container `(healthy)` + VS Code ca 3 `runMode: "docker-compose"`, `backendworker:8080` | `opsdemo-dtc245200120-*`, `"student": "dtc245200120"` | Đạt (đã kiểm tra) |
| 3 | `anh/B3.png` | VS Code ca 6 (`200`, `elapsedMs: 1623`) + log `webapi` `Thu lai lan 1`, `Thu lai lan 2` | `[dtc245200120]` trong log và JSON | Đạt (đã kiểm tra) |
| 4 | `anh/B4.png` | `EduSubmitCompose` `docker compose ps` đủ 4 container `Up`, 3 `(healthy)`, cột `PORTS` | `edusubmit-dtc245200120-*`, log `[dtc245200120]` | Đạt (đã kiểm tra) |
| 5 | `anh/B5.png` | Chia đôi: `compose run realtime-client` nhận điểm `12001` (`score=8`) + RabbitMQ `Connections` | `rabbit@rmq-dtc245200120`, `Grading.Worker-dtc245200120`, `Notification.Api-dtc245200120` | Đạt (đã kiểm tra) |
| 6 | `anh/B6.png` | VS Code `requests.http` ca 5 trả `200 Graded`, `score: 8`, `submissionId: 12001` | `"studentId": "dtc245200120"` | Đạt (đã kiểm tra) |
| 7 | `anh/PT1a.png` | Log Backend `task #1`, `GIA LAP MAT PHAN HOI`, `task #2` cùng `job=12001` | `[dtc245200120]`, `job=12001` | Đạt (đã kiểm tra) |
| 8 | `anh/PT1b.png` | Log `TRUNG KHOA - tra lai ket qua cu` + VS Code ca 16 `GET /api/tasks` trả `count: 3` | `[dtc245200120]`, `dtc245200120-bai-01` | Đạt (đã kiểm tra) |
| 9 | `anh/PT2a.png` | Dừng worker, `realtime-client --no-deps` timeout (`12002`), POST `12003/12004`, Queues `Ready = 3` | `rabbit@rmq-dtc245200120`, `[dtc245200120]` | Đạt (đã kiểm tra) |
| 10 | `anh/PT2b.png` | `start grading-worker` chấm đủ `12002 → 12003 → 12004` theo đúng thứ tự | `[dtc245200120]` trong log | Đạt (đã kiểm tra) |
| 11 | `anh/PT3a.png` | Dừng RabbitMQ: ca 9 trả `HTTP 500`, ca 1 `/health` trả `HTTP 200 Healthy`, bài `12005` kẹt `Processing` | Đường dẫn `dtc245200120`, `edusubmit-dtc245200120-*` | Đạt (đã kiểm tra) |
| 12 | `anh/PT3b.png` | Bật lại RabbitMQ (`12.2 s`/`18.2 s`), `realtime-client` nhận điểm `12006` + `Connections` tự nối lại | `rabbit@rmq-dtc245200120`, `[dtc245200120]` | Đạt (đã kiểm tra) |
| 13 | `anh/PT4.png` | `compose.yaml` dòng `localhost` + `ps -a` `Exited (139)` + `BrokerUnreachableException` `127.0.0.1:5672` | `edusubmit-dtc245200120-grading-worker-1` | Đạt (đã kiểm tra) |
| 14 | `anh/BT3a_RetryKetNoi.png` | (Điểm cộng) Log `grading-worker` retry 4 lần (`1.5 → 2.2 → 4.9 → 8.4 s`), thành công lần 5 | `[dtc245200120]`, `edusubmit-dtc245200120-*` | Đạt (đã kiểm tra) |
| 15 | `anh/BT3b_HTTP503.png` | (Điểm cộng) `POST` trả `HTTP 503` + `Retry-After: 5` + `status: "Failed"`, `GET /health` `200` | `"student": "dtc245200120"` | Đạt (đã kiểm tra) |
| 16 | `anh/BT3c_KhoiPhuc.png` | (Điểm cộng) Bật lại RabbitMQ, `realtime-client` nộp `12002` và nhận `score=8` qua SignalR | `[dtc245200120]`, `edusubmit-dtc245200120-*` | Đạt (đã kiểm tra) |
