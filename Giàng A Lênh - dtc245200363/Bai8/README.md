# Bài 8 – Vận hành hệ thống phân tán

- **MSSV:** `dtc245200363`
- **4 số cuối MSSV:** `0363` → mã job / mã bài nộp bắt đầu từ `36301` (`36300 + 1`)
- **RabbitMQ hostname:** `rmq-dtc245200363` (`rabbit@rmq-dtc245200363`)
- **Tên project Docker Compose:** `opsdemo-dtc245200363`, `edusubmit-dtc245200363`

## 1. Cấu trúc thư mục

```text
Bai 8/
├── OpsDemo/
│   ├── OpsDemo.slnx, compose.yaml, .env, .dockerignore, .gitignore, requests.http
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/         (Program.cs, WebApi.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
│       └── BackendWorker/  (Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
├── EduSubmitCompose/
│   ├── EventDrivenNotificationSystem.slnx, compose.yaml, .env, .dockerignore, .gitignore, requests.http
│   ├── docker/             (Submission.Api.Dockerfile, Notification.Api.Dockerfile, Grading.Worker.Dockerfile, Submission.RealtimeClient.Dockerfile)
│   └── src/                (EduSubmit.Contracts, Submission.Api, Notification.Api, Grading.Worker, Submission.RealtimeClient)
├── anh/                    (B1.png … B6.png, PT1a.png, PT1b.png, PT2a.png, PT2b.png, PT3a.png, PT3b.png, PT4.png)
└── README.md
```

## 2. Checklist ảnh chụp cần nộp

| Ảnh | Phần / Bước | Nội dung cần thấy trong ảnh | Trạng thái |
|---|---|---|---|
| `B1.png` | OpsDemo – O3 | 2 terminal `dotnet run` (`BackendWorker`, `WebApi`) + phản hồi ca 4 (`200`, `"student":"dtc245200363"`) | [ ] |
| `B2.png` | OpsDemo – O8 | `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-dtc245200363-...` + phản hồi ca 3 có `"runMode":"docker-compose"` | [ ] |
| `B3.png` | OpsDemo – O9 | Phản hồi ca 6 (`200`, `elapsedMs > 1000`) + terminal `docker compose logs -f webapi` có `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200363]` | [ ] |
| `B4.png` | EduSubmit – E5 | `docker compose ps` thấy 4 container `edusubmit-dtc245200363-...`, 3 `(healthy)`, cột `PORTS` | [ ] |
| `B5.png` | EduSubmit – E6 | Terminal `docker compose run --rm realtime-client` nhận điểm + trình duyệt tab `Connections` có tên kết nối mang `dtc245200363`, góc phải `rabbit@rmq-dtc245200363` | [ ] |
| `B6.png` | EduSubmit – E7 | VS Code: `requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200363"`) bên phải | [ ] |
| `PT1a.png` | Phá thử PT1 | Phản hồi ca 13 (không có `Idempotency-Key`) + danh sách task ở ca 16 | [ ] |
| `PT1b.png` | Phá thử PT1 | Phản hồi ca 15 (có `Idempotency-Key: dtc245200363-bai-01`) + danh sách task ở ca 16 | [ ] |
| `PT2a.png` | Phá thử PT2 | Terminal máy khách (`--no-deps`) + tab `Queues`, hàng `edusubmit.grading.jobs` (cột `Ready`, `Consumers`) | [ ] |
| `PT2b.png` | Phá thử PT2 | Log `grading-worker` sau khi `start` lại (mã bài nộp, giờ) | [ ] |
| `PT3a.png` | Phá thử PT3 | Phản hồi ca 9, ca 1 + bảng `docker compose ps` khi dừng `rabbitmq` | [ ] |
| `PT3b.png` | Phá thử PT3 | Bài nộp mới sau khi bật lại `rabbitmq` | [ ] |
| `PT4.png` | Phá thử PT4 | Dòng `RabbitMq__HostName: localhost` trong `compose.yaml` + `docker compose ps -a` + log `grading-worker` (**nhớ sửa lại `rabbitmq` sau khi chụp!**) | [ ] |

## 3. Ghi chép phá thử PT1–PT4

> **Hướng dẫn:** Với mỗi ca, hãy ghi **Dự đoán** trước khi chạy thao tác, chụp ảnh tương ứng vào `anh/`, sau đó tự điền **Kết quả thật** và **Giải thích** bằng số liệu/mã job/tên container quan sát được trên máy.

| Mã | Ảnh | Dự đoán (ghi trước khi chạy) | Kết quả thật (đã chạy trên máy) | Giải thích (gợi ý theo khái niệm) |
|---|---|---|---|---|
| **PT1** | `PT1a.png`, `PT1b.png` | _Tự viết theo dự đoán cá nhân_ | **PT1a** (`jobId: 36302`, không khóa): Backend tạo `task #2` rồi giả lập mất phản hồi `500`; `WebApi` thử lại sau `808 ms` → Backend tạo thêm `task #3` (`201`, `replay: false`, `elapsedMs: 819`). `GET /api/tasks` có **2 task** cho `36302`. **PT1b** (`jobId: 36303`, `Idempotency-Key: dtc245200363-bai-01`): Backend tạo `task #4` rồi trả `500`; `WebApi` thử lại sau `466 ms` → Backend nhận ra trùng khóa (`TRUNG KHOA - tra lai ket qua cu`), trả lại `task #4` (`200`, `replay: true`, `elapsedMs: 472`). `GET /api/tasks` chỉ có **1 task** cho `36303`. | Lỗi **send-omission** (bỏ sót khi gửi: việc đã làm nhưng phản hồi mất). `StandardResilienceHandler` mặc định retry cả `POST` khi gặp `500`, nên không có khóa sẽ tạo task trùng. Có `Idempotency-Key`, backend lưu kết quả theo khóa và trả lại kết quả cũ (**lũy đẳng**). |
| **PT2** | `PT2a.png`, `PT2b.png` | _Tự viết theo dự đoán cá nhân_ | Khi dừng `grading-worker`: `realtime-client --no-deps` nộp `36303` (`Processing`) rồi chờ 15s báo `Qua thoi gian cho thong bao SubmissionGraded.`. Nộp thêm `36304`, `36305` đều trả `202 Processing`. Hàng đợi bền `edusubmit.grading.jobs` (`Features: D`) giữ **`Ready: 3`**, **`Consumers: 0`** (`edusubmit.notifications.submission-graded`: `Ready: 0`, `Consumers: 1`). Khi `start` lại `grading-worker`, worker chấm đúng thứ tự: `36303` (`02:54:30`), `36304` (`02:54:32`), `36305` (`02:54:34`), đều `score=8`. | **Lỗi một phần**: API và RabbitMQ vẫn sống, người dùng nộp bài vẫn nhận `202`. Bài không mất vì hàng đợi khai báo `durable: true` (`D`). Khi worker sống lại, xử lý tiếp theo đúng thứ tự FIFO. |
| **PT3** | `PT3a.png`, `PT3b.png` | _Tự viết theo dự đoán cá nhân_ | Khi dừng `rabbitmq` (`Exited (0)`): **ca 9** (`POST /api/submissions`) trả **`500 Internal Server Error`**; **ca 1** (`GET /health`) vẫn trả **`Healthy`** (`submission-api` và `notification-api` vẫn `(healthy)`). **PT3 bước 6**: `GET /api/submissions/36306` trả `Processing` dù `POST` lỗi `500` (vì API ghi vào `SubmissionStore` trước khi `PublishAsync` lỗi). Sau khi bật lại `rabbitmq` (chờ ~28s tới `healthy`), `realtime-client` nộp `36307` (`02:55:15`) và nhận `score=8` qua SignalR (`02:55:17`). | RabbitMQ là **phụ thuộc chung** của cả 3 dịch vụ. `/health` chỉ hỏi tiến trình còn trả lời HTTP không, không kiểm tra kết nối RabbitMQ nên vẫn `Healthy`. `Grading.Worker` và `Notification.Api` tự kết nối lại khi RabbitMQ lên lại (`AutorecoveringConnection`). |
| **PT4** | `PT4.png` | _Tự viết theo dự đoán cá nhân_ | Đổi tạm `RabbitMq__HostName: localhost` ở `grading-worker` → `docker compose up -d` chỉ tạo lại mỗi `grading-worker`. Worker thoát ngay **`Exited (139)`** với lỗi `BrokerUnreachableException` → `Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. (Đã sửa lại `rabbitmq` và `up -d` → worker `Up` trở lại.) | Trong container, `localhost` (`127.0.0.1`) là **chính container đó**, không có RabbitMQ bên trong. Bài 7 dùng `localhost` được vì các dịch vụ chạy trực tiếp trên máy thật cùng host. Trong Docker Compose phải dùng **tên service** (`rabbitmq`). |

## 4. Lệnh chạy nhanh

### Kiểm tra Docker & image cần thiết (Phần 1)
```powershell
dotnet --version
docker version
docker pull mcr.microsoft.com/dotnet/sdk:10.0
docker pull mcr.microsoft.com/dotnet/aspnet:10.0
docker pull mcr.microsoft.com/dotnet/runtime:10.0
docker pull rabbitmq:3-management
```

### OpsDemo (Phần 2)
```powershell
cd "E:\Bai 8\OpsDemo"
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
# Khi cần dừng:
docker compose down
```

### EduSubmitCompose (Phần 3)
```powershell
cd "E:\Bai 8\EduSubmitCompose"
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
# PT2: nhớ thêm --no-deps
docker compose run --rm --no-deps realtime-client
# Khi cần dừng:
docker compose down
```
