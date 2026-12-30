# Tài liệu Vận hành Hệ thống (Operations Runbook) – Bài 8

- **Sinh viên thực hiện:** Bùi Thị Ngọc Hoa – `dtc245200039`
- **Hệ thống áp dụng:** `OpsDemo` (PI 8.2) & `EduSubmitCompose` (PI 8.3 + BT3/BT4)
- **Môi trường chuẩn:** Windows PowerShell, `.NET 10.0.403`, Docker Desktop (Linux containers), `rabbitmq:3-management`.

---

## 1. Kiểm tra trước khi vận hành (Pre-flight Checklist)

### 1.1. Kiểm tra công cụ & base images
```powershell
dotnet --version          # Mong đợi: 10.0.x
docker version            # Phải có cả mục Client và Server
docker images             # Đủ 4 image nền: sdk:10.0, aspnet:10.0, runtime:10.0, rabbitmq:3-management
```
Nếu chưa có 4 image nền, tải trước một lần:
```powershell
docker pull mcr.microsoft.com/dotnet/sdk:10.0
docker pull mcr.microsoft.com/dotnet/aspnet:10.0
docker pull mcr.microsoft.com/dotnet/runtime:10.0
docker pull rabbitmq:3-management
```

### 1.2. Kiểm tra cấu hình định danh MSSV
Đảm bảo **4 tệp** sau cùng dùng MSSV chữ thường `dtc245200039`:
- `OpsDemo/src/Shared/StudentInfo.cs` → `Mssv = "dtc245200039"`
- `OpsDemo/.env` → `MSSV=dtc245200039`
- `EduSubmitCompose/src/EduSubmit.Contracts/StudentInfo.cs` → `Mssv = "dtc245200039"`
- `EduSubmitCompose/.env` → `MSSV=dtc245200039`

### 1.3. Kiểm tra cổng trống trước khi khởi chạy
| Hệ thống | Cổng trên máy thật | Dịch vụ sử dụng |
|---|---|---|
| `OpsDemo` | `5000`, `5100` | `WebApi` (`5000:8080`), `BackendWorker` (`5100:8080`) |
| `EduSubmitCompose` | `5200`, `5300`, `5672`, `15672` | `submission-api` (`5200:8080`), `notification-api` (`5300:8080`), `rabbitmq` (`5672`, `15672`) |

> **Lưu ý:** Không chạy đồng thời `dotnet run` và Docker Compose trên cùng cổng; tắt các container RabbitMQ khác đang chiếm cổng `5672`/`15672` trước khi bật `EduSubmitCompose`.

---

## 2. Quy trình vận hành `OpsDemo` (Phần 2 – PI 8.2)

### 2.1. Khởi chạy bằng Docker Compose
```powershell
cd "d:\Bài 8\OpsDemo"
docker compose up -d --build
```
*(Luôn dùng `--build` sau khi sửa mã nguồn để Docker đóng gói image mới.)*

### 2.2. Kiểm tra trạng thái & sức khỏe (Health Check)
Chờ khoảng **15 giây** để `HEALTHCHECK` (`dotnet <App>.dll --health`) hoàn tất:
```powershell
docker compose ps
```
**Mong đợi:** Cả `opsdemo-dtc245200039-backendworker-1` và `opsdemo-dtc245200039-webapi-1` đều ở trạng thái `Up ... (healthy)`.

Kiểm tra nhanh các endpoint bằng `OpsDemo/requests.http` hoặc PowerShell:
```powershell
Invoke-RestMethod http://localhost:5000/health        # 200 Healthy (liveness)
Invoke-RestMethod http://localhost:5000/health/ready  # 200 Healthy (readiness: gọi được Backend)
Invoke-RestMethod http://localhost:5000/api/config    # runMode = "docker-compose", backendUrl = "http://backendworker:8080"
Invoke-RestMethod http://localhost:5000/api/status    # 200 OK, webapi và backend là 2 mã container khác nhau
```

### 2.3. Kiểm thử chịu lỗi (Retry, Timeout, Idempotency-Key)
- Mở luồng log trực tiếp ở terminal phụ:
  ```powershell
  docker compose logs -f webapi
  ```
- Gửi lần lượt các ca trong `OpsDemo/requests.http`:
  - **Ca 5 → 6** (`fail x 2`): WebApi tự retry 2 lần (exponential backoff + jitter), trả `200 OK`.
  - **Ca 7 → 8** (`slow 3000ms x 1`): vượt `AttemptTimeout = 2s` → `TimeoutRejectedException` → retry thành công `200 OK`.
  - **Ca 9 → 10** (`fail x 10`): thử tối đa 4 lần rồi trả `503 Service Unavailable`.
  - **Ca 11** (`DELETE /admin/fault`): tắt công tắc lỗi.
  - **Ca 12 → 16** (`lose-reply`): kiểm chứng trùng task khi thiếu `Idempotency-Key` và chống trùng (`replay: true`) khi có `Idempotency-Key`.

### 2.4. Dừng êm, giết ngay và dọn dẹp
```powershell
# Dừng êm (gửi SIGTERM -> .NET chạy StopAsync, xử lý nốt task, thoát mã 0)
docker compose stop backendworker
docker compose logs backendworker --tail 10

# Bật lại
docker compose start backendworker

# Tắt và gỡ toàn bộ container + mạng nội bộ (image vẫn giữ lại)
docker compose down
```

---

## 3. Quy trình vận hành `EduSubmitCompose` (Phần 3 – PI 8.3 + BT3/BT4)

### 3.1. Build toàn bộ image (kể cả máy khách thuộc profile `client`)
```powershell
cd "d:\Bài 8\EduSubmitCompose"
docker compose --profile client build
```

### 3.2. Khởi chạy cả hệ thống bằng một lệnh
```powershell
docker compose up -d
```
Chờ khoảng **20–25 giây** để RabbitMQ đạt `healthy` (`check_port_connectivity`) và các dịch vụ .NET khởi động xong, sau đó kiểm tra:
```powershell
docker compose ps
```
**Mong đợi (5 container):**
- `edusubmit-dtc245200039-rabbitmq-1`: `Up (healthy)` – cổng `5672`, `15672`
- `edusubmit-dtc245200039-submission-api-1`: `Up (healthy)` – cổng `5200->8080`
- `edusubmit-dtc245200039-notification-api-1`: `Up (healthy)` – cổng `5300->8080`
- `edusubmit-dtc245200039-grading-worker-1`: `Up` (không mở cổng ra ngoài)
- `edusubmit-dtc245200039-analytics-worker-1`: `Up` (không mở cổng ra ngoài)

### 3.3. Chạy máy khách SignalR trong container
```powershell
# Chạy bình thường (tự xóa container sau khi chạy xong nhờ --rm)
docker compose run --rm realtime-client

# Chạy thí nghiệm khi cố tình tắt grading-worker (KHÔNG tự bật lại dịch vụ phụ thuộc)
docker compose run --rm --no-deps realtime-client
```
**Mong đợi:** Kết nối `http://notification-api:8080/hubs/submissions`, nộp bài `3901`, nhận kết quả SignalR `score=8` sau ~2 giây.

### 3.4. Giám sát qua trang quản trị RabbitMQ
- Truy cập: `http://localhost:15672` (tài khoản `guest` / `guest`).
- **Góc phải trên:** hiện đúng tên node `rabbit@rmq-dtc245200039`.
- **Tab Connections:** có kết nối `Grading.Worker-dtc245200039`, `Notification.Api-dtc245200039`, `Analytics.Worker-dtc245200039`.
- **Tab Queues:**
  - `edusubmit.grading.jobs` (`Features: D` – hàng đợi bền chứa job chờ chấm).
  - `edusubmit.notifications.submission-graded` (`Features: D`).
  - `edusubmit.analytics.submission-events` (`Features: D`).
- **Tab Exchanges → `edusubmit.submission.events` → Bindings:**
  - `edusubmit.notifications.submission-graded` ← `submission.graded`
  - `edusubmit.analytics.submission-events` ← `submission.received` và `submission.graded`

### 3.5. Dừng và dọn dẹp hệ thống
```powershell
cd "d:\Bài 8\EduSubmitCompose"
docker compose down
```

---

## 4. Quy trình Quan sát & Giám sát (Observability)

| Mục tiêu | Lệnh thực hiện | Ý nghĩa cần kiểm tra |
|---|---|---|
| Xem container đang chạy & sức khỏe | `docker compose ps` | Trạng thái `Up (healthy)` và ánh xạ cột `PORTS` |
| Xem cả container đã thoát & mã thoát | `docker compose ps -a` | Mã `0` = dừng êm; `137` = bị `SIGKILL`; `139`/`1` = lỗi ứng dụng |
| Theo dõi log có cấu trúc theo thời gian thực | `docker compose logs -f <service>` | Lọc theo tiền tố `[dtc245200039]` và các trường `{Calls}`, `{ElapsedMs}`, `{JobId}` |
| Giám sát CPU / RAM từng container | `docker stats` | Mỗi dịch vụ .NET chỉ chiếm vài chục MiB RAM (`Ctrl+C` để thoát) |
| Kiểm tra dung lượng image | `docker images` | Image runtime ~300–345 MB (nhẹ hơn ~4 lần so với SDK 1,3 GB) |

---

## 5. Sổ tay xử lý sự cố (Troubleshooting Runbook)

| Hiện tượng / Lỗi | Nguyên nhân gốc | Cách khắc phục |
|---|---|---|
| `Bind for 0.0.0.0:5672 failed: port is already allocated` | Còn container RabbitMQ khác (ví dụ `edusubmit-rabbitmq` Bài 7 hoặc `notif-rabbitmq`) giữ cổng `5672`/`15672`. | Chạy `docker ps` tìm container chiếm cổng, sau đó `docker stop <tên>` hoặc `docker rm -f edusubmit-rabbitmq`, rồi `docker compose up -d` lại. |
| `port is already allocated` ở cổng `5000`/`5100`/`5200`/`5300` | Còn tiến trình `dotnet run` hoặc project Compose khác đang chạy. | Nhấn `Ctrl+C` ở cửa sổ `dotnet run` hoặc chạy `docker compose down` ở thư mục kia. |
| `grading-worker` thoát ngay (`Exited (139)`), log `SocketException (111): Connection refused` | Đặt nhầm `RabbitMq__HostName: localhost` trong `compose.yaml` (trong container, `localhost` là chính container đó). | Đổi thành tên service `RabbitMq__HostName: rabbitmq` trong `compose.yaml`, rồi chạy `docker compose up -d`. |
| `POST /api/submissions` trả `503` (`RabbitMQ khong san sang`) và bài chuyển `Failed` | Container `rabbitmq` đang tắt hoặc chưa khởi động xong (cơ chế bảo vệ BT3). | Kiểm tra `docker compose ps -a`, bật lại bằng `docker compose start rabbitmq`, chờ ~20–25s cho `healthy` rồi nộp lại. |
| Container API báo `(unhealthy)` | Thiếu `return 0;` sau `app.Run();`, sai đối số `--health`, hoặc ứng dụng lỗi khi khởi động. | Xem chi tiết bằng `docker compose logs <service>`, sửa code rồi `docker compose up -d --build`. |
| Sửa code nhưng container vẫn chạy bản cũ | Quên cờ `--build`. | Chạy `docker compose up -d --build` (với `realtime-client`: `docker compose --profile client build`). |
| Tên container thiếu MSSV (`opsdemo--webapi-1`) | Thiếu tệp `.env` hoặc Windows tự đổi tên thành `.env.txt`. | Đảm bảo tệp tên đúng `.env` nằm cùng thư mục `compose.yaml`, chứa `MSSV=dtc245200039`. |
| `error during connect` / `Cannot connect to the Docker daemon` | Docker Desktop chưa mở hoặc chưa khởi động xong. | Mở Docker Desktop, chờ biểu tượng cá voi ổn định rồi chạy lại lệnh. |

---

## 6. Bảng lệnh vận hành nhanh (Quick Reference)

```powershell
# OpsDemo
cd "d:\Bài 8\OpsDemo"
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
docker compose down

# EduSubmitCompose
cd "d:\Bài 8\EduSubmitCompose"
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
docker compose logs -f grading-worker analytics-worker
docker compose down
```
