# Bài 8 — Vận hành hệ thống phân tán với Docker Compose, quan sát và xử lý lỗi

- **Họ và tên**: Phạm Long Vũ
- **MSSV**: `dtc241200004`
- **Nhánh nộp bài**: `bai8`

---

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/
│   ├── OpsDemo.slnx, compose.yaml, .env, .dockerignore, .gitignore, requests.http
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/ (Program.cs, WebApi.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
│       └── BackendWorker/ (Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
├── EduSubmitCompose/
│   ├── EventDrivenNotificationSystem.slnx, compose.yaml, .env, .dockerignore, .gitignore, requests.http
│   ├── docker/ (Submission.Api.Dockerfile, Notification.Api.Dockerfile, Grading.Worker.Dockerfile, Submission.RealtimeClient.Dockerfile)
│   └── src/ (EduSubmit.Contracts, Submission.Api, Notification.Api, Grading.Worker, Submission.RealtimeClient)
├── anh/
│   └── 1.png, B2.png, B3.png, B4.png, B5.png, B6.png, PT1a.png, PT1b.png, PT2a.png, PT2b.png, PT3a.png, PT3b.png, PT4.png
└── README.md
```

---

## 2. Giải thích các kỹ thuật vận hành đã áp dụng

### 2.1. Dockerfile nhiều giai đoạn (Multi-stage build)
- Giai đoạn `build` dùng `mcr.microsoft.com/dotnet/sdk:10.0` để `restore` và `publish`. Chép `*.csproj` và project/tệp dùng chung trước rồi mới chép toàn bộ mã nguồn để tận dụng Docker layer cache.
- Giai đoạn chạy cuối cùng:
  - Dịch vụ web/API (`WebApi`, `BackendWorker`, `Submission.Api`, `Notification.Api`) dùng `mcr.microsoft.com/dotnet/aspnet:10.0` (nhẹ hơn SDK, đủ ASP.NET Core Runtime, bỏ mã nguồn `.cs` và compiler).
  - Ứng dụng console (`Grading.Worker`, `Submission.RealtimeClient`) dùng `mcr.microsoft.com/dotnet/runtime:10.0` (nhẹ nhất vì không cần Kestrel/HTTP).

### 2.2. Tên service vs `localhost` trong Docker Compose
- Bên trong mỗi container, `localhost` trỏ về **chính container đó**, không phải máy thật hay container khác.
- Docker Compose tạo mạng nội bộ và DNS theo **tên service**:
  - `OpsDemo`: `WebApi` gọi `BackendWorker` qua `BackendUrl=http://backendworker:8080`.
  - `EduSubmitCompose`: cả 3 dịch vụ .NET kết nối RabbitMQ qua `RabbitMq__HostName: rabbitmq`; `realtime-client` gọi `http://submission-api:8080` và `http://notification-api:8080`.

### 2.3. Health check (`/health` vs `/health/ready`) và `service_healthy`
- `/health`: chỉ kiểm tra **liveness** (tiến trình web còn sống và trả HTTP 200). Docker dùng `--health` (`dotnet <Ten>.dll --health`) vì image `aspnet:10.0` không có sẵn `curl`.
- `/health/ready`: kiểm tra **readiness** (tiến trình gọi được dịch vụ phụ thuộc `BackendWorker` qua `BackendNoRetry`).
- Trong `compose.yaml`, `depends_on: ... condition: service_healthy` đảm bảo dịch vụ phụ thuộc **thật sự sẵn sàng** (với RabbitMQ dùng `rabbitmq-diagnostics -q check_port_connectivity` thay cho `ping`).

### 2.4. Cấu hình phân lớp & Retry có backoff + jitter
- `WebApi` đọc cấu hình theo thứ tự ưu tiên: `appsettings.json` → `appsettings.{Environment}.json` → biến môi trường (kèm tiền tố `DEMO_`) → đối số dòng lệnh (`AddCommandLine(args)` nạp lại để giữ ưu tiên cao nhất).
- `AddStandardResilienceHandler` cấu hình: `AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3`, `BackoffType = Exponential` (`Delay = 1s`), `UseJitter = true`. **Không** đặt `HttpClient.Timeout = 5s` vì timeout của `HttpClient` bao trùm toàn bộ chuỗi retry.

### 2.5. Lũy đẳng (Idempotency) và `Idempotency-Key`
- Khi xảy ra lỗi mất phản hồi (`lose-reply`: Backend đã xử lý xong nhưng trả `500`), retry tự động gửi lại `POST` sẽ làm **tạo trùng task** nếu không có khóa lũy đẳng.
- Gửi kèm header `Idempotency-Key` (`dtc241200004-bai-01`) giúp `BackendWorker` nhận ra khóa đã tồn tại và trả lại kết quả cũ (`HTTP 200`, `replay: true`) mà không tạo bản ghi mới.

### 2.6. Dừng êm (`SIGTERM`) vs giết ngay (`SIGKILL`)
- `docker compose stop` gửi `SIGTERM` → .NET gọi `StopAsync` (xử lý nốt task còn lại, ghi log `Tam biet!`), thoát mã `0`.
- `docker compose kill` gửi `SIGKILL` → dừng ngay lập tức, không kịp dọn dẹp, thoát mã `137`.

---

## 3. Bảng kết quả phá thử (`PT1` – `PT4`)

| Ca | Thao tác | Dự đoán | Kết quả thật (từ ảnh chụp) | Giải thích | Ảnh |
|---|---|---|---|---|---|
| **PT1a** | OpsDemo: bật `lose-reply` (1 lần), gửi `POST /api/jobs` **không** có `Idempotency-Key` (ca 12 → 13 → 16) | WebApi tưởng lỗi nên retry và có thể tạo trùng task ở Backend. | Log WebApi: `[dtc241200004] Thu lai lan 1 sau 1225 ms. Ly do: HTTP 500` → `POST /api/jobs job=401 key=(khong co) -> Backend 201 sau 1274 ms`. Ca 16 (`GET /api/tasks`): **`"count": 2`**. | Dạng lỗi *send-omission* (xử lý xong nhưng mất phản hồi). `StandardResilienceHandler` tự retry `POST`, vì không có khóa nên `TaskStore` tạo **2 task** cho cùng 1 job `401`. | [PT1a.png](anh/PT1a.png) |
| **PT1b** | OpsDemo: bật `lose-reply` (1 lần), gửi `POST /api/jobs` **có** `Idempotency-Key: dtc241200004-bai-01` (ca 14 → 15 → 16) | Backend nhận ra khóa trùng, không tạo thêm task thứ 4. | Log WebApi: `[dtc241200004] Thu lai lan 1 sau 247 ms. Ly do: HTTP 500` → `POST /api/jobs job=402 key=dtc241200004-bai-01 -> Backend 200 sau 256 ms`. Ca 16: **`"count": 3`** (chỉ tăng 1). | Nhờ `Idempotency-Key`, lần retry thứ 2 được Backend nhận diện là gửi lại nên trả `200` với kết quả cũ (`replay: true`) — đạt tính **lũy đẳng**. | [PT1b.png](anh/PT1b.png) |
| **PT2a** | EduSubmit: `docker compose stop grading-worker`, chạy `realtime-client --no-deps`, gửi ca 4 thêm 2 lần, mở tab Queues | Bài nộp không mất mà xếp chờ trong hàng đợi `edusubmit.grading.jobs`. | `edusubmit.grading.jobs` (`D` - durable): **`Ready = 3`, `Unacked = 0`, `Total = 3`**. | Đây là **lỗi một phần** (*partial failure*): API và RabbitMQ vẫn chạy, nhận bài bình thường; hàng đợi bền giữ toàn bộ 3 job chưa có consumer xử lý. | [PT2a.png](anh/PT2a.png) |
| **PT2b** | EduSubmit: `docker compose start grading-worker`, chờ ~10s, xem log | Worker bật lại sẽ tự lấy và chấm lần lượt 3 bài tồn theo thứ tự. | Log `grading-worker-1`: `[03:55:26] Da cham submission 403: score=8`, `[03:55:28] Da cham submission 404: score=8`, `[03:55:30] Da cham submission 405: score=8` (cách nhau đúng 2 giây/bài). | Nhờ tách rời thời gian qua RabbitMQ và hàng đợi `durable`, không bài nào bị mất khi worker tạm dừng. | [PT2b.png](anh/PT2b.png) |
| **PT3a** | EduSubmit: `docker compose stop rabbitmq`, gửi ca 9 rồi ca 1, xem `docker compose ps` | API vẫn sống (`/health` 200) nhưng không gửi được job khi mất broker. | `docker compose ps` vẫn hiện `submission-api` `(healthy)`, `notification-api` `(healthy)` và `grading-worker` `Up 2 minutes`, trong khi `rabbitmq` đã dừng. | RabbitMQ là **phụ thuộc chung**. `/health` chỉ kiểm tra tiến trình API còn sống chứ **không** kiểm tra kết nối tới RabbitMQ nên vẫn báo `healthy`. | [PT3a.png](anh/PT3a.png) |
| **PT3b** | EduSubmit: `docker compose start rabbitmq`, chờ ~25s, chạy `realtime-client` | Hệ thống hồi phục và chấm bình thường bài mới. | `realtime-client`: `[03:58:58] Da nop submission 407, status=Processing` → `[03:59:00] SignalR: submission 407 da cham xong, score=8`. | Sau khi RabbitMQ mở lại cổng `5672`, luồng `Submission.Api → RabbitMQ → Grading.Worker → Notification.Api → SignalR` hoạt động lại bình thường. | [PT3b.png](anh/PT3b.png) |
| **PT4** | EduSubmit: thử đổi `RabbitMq__HostName` từ `rabbitmq` sang `localhost` ở `grading-worker` trong `compose.yaml` (rồi trả lại `rabbitmq` sau khi thử) | Trong container, `localhost` là chính container đó nên không kết nối được container RabbitMQ. | `grading-worker-1` lỗi kết nối và dừng tại `ConnectionFactory.CreateConnectionAsync` (`/src/Grading.Worker/Program.cs:line 20`). Sau khi sửa lại `RabbitMq__HostName: rabbitmq`, cả 3 dịch vụ đều kết nối lại đúng tên service. | Trong Docker Compose phải dùng **tên service** (`rabbitmq`), không dùng `localhost`. File `compose.yaml` nộp bài đã đặt lại đúng `rabbitmq` ở cả 3 dịch vụ. | [PT4.png](anh/PT4.png) |

---

## 4. Danh sách ảnh minh chứng

| Ảnh | Nội dung |
|---|---|
| [1.png](anh/1.png) | Hai terminal `dotnet run` cho `BackendWorker` (`:5100`) và `WebApi` (`:5000`) |
| [B2.png](anh/B2.png) | `docker compose ps` của `OpsDemo` (2 container `healthy`) + ca 3 `GET /api/config` |
| [B3.png](anh/B3.png) | `OpsDemo` retry (ca 6 trả `200`, `elapsedMs > 1000`, log `Thu lai lan 1, 2`) |
| [B4.png](anh/B4.png) | `docker compose ps` của `EduSubmitCompose` (4 container, 3 `healthy`) |
| [B5.png](anh/B5.png) | `docker compose run --rm realtime-client` nhận điểm + trang quản trị RabbitMQ tab Connections |
| [B6.png](anh/B6.png) | `EduSubmitCompose/requests.http` ca 5 trả `200`, `"status":"Graded"` |
| [PT1a.png](anh/PT1a.png), [PT1b.png](anh/PT1b.png) | Phá thử `lose-reply` không khóa (`count: 2`) vs có `Idempotency-Key` (`count: 3`, HTTP `200`) |
| [PT2a.png](anh/PT2a.png), [PT2b.png](anh/PT2b.png) | Dừng `grading-worker` (`Ready: 3`) và bật lại (chấm tuần tự `403`, `404`, `405`) |
| [PT3a.png](anh/PT3a.png), [PT3b.png](anh/PT3b.png) | Dừng `rabbitmq` (API vẫn `healthy`) và bật lại (chấm `407`, `score=8`) |
| [PT4.png](anh/PT4.png) | Minh họa cấu hình `localhost` trong `compose.yaml` và log worker |
