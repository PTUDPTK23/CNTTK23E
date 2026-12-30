# BÁO CÁO THỰC HÀNH BÀI 8: DOCKER COMPOSE & PHÁ THỬ HỆ THỐNG PHÂN TÁN (OpsDemo và EduSubmit)

- **Họ và tên:** Bế Thị Thu Uyên
- **MSSV:** `dtc245200078`
- **Lớp:** `CNTT K23E`
- **Học phần:** Phát triển ứng dụng phân tán
- **Nội dung thực hành:** Chạy nhiều tiến trình, đóng gói dịch vụ, theo dõi trạng thái, phá thử PT1–PT4 và mở rộng BT3, BT4.
- **Hạ tầng:** Windows, PowerShell, Docker Desktop, Docker Compose và RabbitMQ (`3-management`, node `rabbit@rmq-dtc245200078`) với hàng đợi `edusubmit.grading.jobs` và Topic Exchange `edusubmit.submission.events`.
- **Công nghệ:** .NET 10, ASP.NET Core Web API, RabbitMQ.Client và SignalR.

---

## Giới thiệu và mục tiêu thực hành

Trong Bài 8, em vận hành hệ thống phân tán qua hai kịch bản: **OpsDemo** (chạy trực tiếp trên Windows rồi chuyển sang Docker Compose để kiểm tra cấu hình mạng và lỗi HTTP/mất phản hồi) và **EduSubmitCompose** (kiểm tra luồng nộp bài → chấm bài → thông báo qua RabbitMQ và SignalR).

Trên nền tảng đã có, em thực hiện đầy đủ các ca phá thử **PT1–PT4**, đồng thời triển khai phần mở rộng **BT3** (cấu hình `restart: on-failure` cho các dịch vụ và retry backoff `1, 2, 4, 8, 16s` + jitter `0–500ms` khi kết nối RabbitMQ trong `Grading.Worker`) và **BT4** (`Analytics.Worker` tách riêng project, Dockerfile và binding queue `edusubmit.analytics.submissions` vào exchange `edusubmit.submission.events` mà không sửa `Grading.Worker`).

[OpsDemo/requests.http](OpsDemo/requests.http) · [EduSubmitCompose/requests.http](EduSubmitCompose/requests.http) · [Thư mục ảnh minh chứng](anh/)

## 1. Môi trường và lệnh chạy

| Thành phần | Cấu hình trên máy thực hành |
|---|---|
| Máy và công cụ | Windows, PowerShell, VS Code, Docker Desktop |
| Nền tảng | .NET 10 |
| Broker | RabbitMQ `3-management` (`rabbit@rmq-dtc245200078`) |
| Định danh | MSSV `dtc245200078` |
| Cấu trúc thư mục | `OpsDemo/`, `EduSubmitCompose/`, `anh/` |

### 1.1. OpsDemo chạy trực tiếp & Docker Compose

```powershell
# Chạy trực tiếp (2 terminal tại Bai8)
dotnet run --project .\OpsDemo\src\BackendWorker
dotnet run --project .\OpsDemo\src\WebApi

# Chạy bằng Docker Compose
cd .\OpsDemo
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
```

Sau khi kiểm tra xong các ca trên `OpsDemo`, dừng hệ thống trước khi chuyển sang `EduSubmitCompose`:

```powershell
docker compose down
cd ..\EduSubmitCompose
```

### 1.2. EduSubmit chạy bằng Docker Compose

| Dịch vụ | Vai trò | Cổng / Kết nối |
|---|---|---|
| `submission-api` | Tiếp nhận bài nộp, đẩy job vào hàng đợi | `http://localhost:5200` (`restart: on-failure`) |
| `notification-api` | Nhận sự kiện `submission.graded`, đẩy SignalR | `http://localhost:5300` (`restart: on-failure`) |
| `grading-worker` | Tiêu thụ job, chấm điểm, phát sự kiện | `restart: on-failure` + retry backoff |
| `analytics-worker` | Lắng nghe sự kiện qua queue riêng (BT4) | `edusubmit/analytics-worker:bai8` (`restart: on-failure`) |
| `rabbitmq` | Broker & Management UI | `5672`, `15672` (`http://localhost:15672`) |

```powershell
docker compose up -d --build
docker compose ps -a
```

### 1.3. Bảng lệnh hay dùng (Phụ lục 3)

| Lệnh | Làm gì |
|---|---|
| `docker compose up -d --build` | Build (nếu cần) rồi chạy nền cả hệ thống |
| `docker compose --profile client build` | Build cả image máy khách (EduSubmit) |
| `docker compose ps / ps -a` | Ai đang chạy / thêm container đã thoát và mã thoát |
| `docker compose logs -f <service>` | Xem log trực tiếp |
| `docker compose stop <service> / start <service>` | Dừng êm / bật lại |
| `docker compose kill <service>` | Giết ngay |
| `docker compose run --rm <service>` | Chạy một lần rồi xóa |
| `docker compose run --rm --no-deps <service>` | Như trên, không bật dịch vụ phụ thuộc |
| `docker stats / docker images` | Tài nguyên / danh sách image |
| `docker compose down` | Xóa container và mạng (image vẫn còn) |

## 2. Kết quả thực hành và ảnh minh chứng

| Ảnh | Thao tác / Phạm vi | Kết quả quan sát trên máy |
|---|---|---|
| [B1.png](anh/B1.png) | Chạy hai tiến trình `OpsDemo` & kiểm tra trạng thái | Xác nhận luồng gọi HTTP giữa `WebApi` và `BackendWorker`. |
| [B2.png](anh/B2.png) | Chạy `OpsDemo` bằng Docker Compose & đọc cấu hình | Hai container hoạt động trên mạng Compose và phân giải đúng tên dịch vụ. |
| [B3.png](anh/B3.png) | Giả lập lỗi 503 & theo dõi cơ chế thử lại | Ghi nhận các lượt retry và phản hồi cuối cùng của `WebApi`. |
| [B4.png](anh/B4.png) | Kiểm tra `docker compose ps` của `EduSubmitCompose` | Các container chạy đúng trạng thái và công bố cổng `5200`, `5300`, `5672`, `15672`. |
| [B5.png](anh/B5.png) | Nộp bài qua client & kiểm tra kết nối RabbitMQ | Xác nhận luồng chấm bài và đẩy sự kiện qua broker/SignalR. |
| [B6.png](anh/B6.png) | Tra cứu thông báo / kết quả chấm bài | Xác nhận trạng thái `Graded` và điểm số trả về. |
| [B7.png](anh/B7.png) | Chạy & đối chiếu `Analytics.Worker` (BT4) | Xác nhận binding `edusubmit.analytics.submissions` (`#`) trên `edusubmit.submission.events` cùng log khởi động worker. |
| [BT3.png](anh/BT3.png) | Kiểm chứng retry backoff khi dừng `rabbitmq` (BT3) | Log ghi nhận `[dtc245200078] RabbitMQ chua san sang (lan 1/5)... Thu lai sau 1312ms...` và phục hồi khi bật lại broker. |

![B1](anh/B1.png)
![B2](anh/B2.png)
![B3](anh/B3.png)
![B4](anh/B4.png)
![B5](anh/B5.png)
![B6](anh/B6.png)
![B7](anh/B7.png)
![BT3](anh/BT3.png)

## 3. Bảng phá thử PT1–PT4

| Ca | Dự đoán | Ảnh | Kết quả thật & giải thích |
|---|---|---|---|
| PT1 | Bật `lose-reply` 1 lần làm mất phản hồi phía client, backend vẫn xử lý. | [PT1a.png](anh/PT1a.png), [PT1b.png](anh/PT1b.png) | Đã thực hiện trên `OpsDemo` (lỗi mất phản hồi phía client vẫn giữ xử lý phía backend; kiểm chứng hành vi lặp/idempotency). |
| PT2 | Dừng `grading-worker` làm hàng đợi `edusubmit.grading.jobs` dồn `Ready`; bật lại sẽ chấm dồn. | [PT2a.png](anh/PT2a.png), [PT2b.png](anh/PT2b.png) | Đúng: `realtime-client` (`--no-deps`) timeout khi chờ `SubmissionGraded`, hàng đợi `durable: true` dồn `Ready = 3` (các bài `7806`–`7810`). Bật lại worker chấm dồn theo thứ tự (`7807`–`7810`, `score=8`, `05:38:14`–`05:38:20`). |
| PT3 | Dừng `rabbitmq` làm Ca 9 lỗi; bật lại phục hồi kết nối, bài cũ lúc tắt không tự bù. | [PT3a.png](anh/PT3a.png), [PT3b.png](anh/PT3b.png) | Đúng: dừng `rabbitmq` làm Ca 9 trả `HTTP/1.1 500 Internal Server Error`. Bật lại `rabbitmq` (`Healthy`), `realtime-client` nộp `7815` và nhận `score=8` (`05:42:04`). |
| PT4 | Đổi `RabbitMq__HostName` sang `localhost` làm worker lỗi vì trỏ về chính container. | [PT4.png](anh/PT4.png) | Đúng: đổi dòng 44 của `compose.yaml` sang `RabbitMq__HostName=localhost` làm `grading-worker-1` thoát `Exited (139)` với `BrokerUnreachableException` (`127.0.0.1:5672`, `Program.cs:line 18`). Đã khôi phục về `rabbitmq`. |

![PT1a](anh/PT1a.png)
![PT1b](anh/PT1b.png)
![PT2a](anh/PT2a.png)
![PT2b](anh/PT2b.png)
![PT3a](anh/PT3a.png)
![PT3b](anh/PT3b.png)
![PT4](anh/PT4.png)

## 4. Trả lời câu hỏi trọng tâm

### 4.1. Image và container khác nhau thế nào?
**Image** là gói cấu hình và mã nguồn/runtime bất biến dùng làm khuôn mẫu; **container** là phiên bản đang chạy (hoặc đã dừng) được khởi tạo từ image đó với vòng đời, mạng và trạng thái riêng. Trong `EduSubmitCompose`, các image như `edusubmit/submission-api:bai8`, `edusubmit/notification-api:bai8`, `edusubmit/grading-worker:bai8` và `edusubmit/analytics-worker:bai8` sinh ra các container tương ứng.

### 4.2. Vì sao phải đặt `RabbitMq__HostName` là `rabbitmq` thay vì `localhost`?
Trong mạng Docker Compose, `localhost` bên trong container trỏ về chính container đó, không phải broker. Đặt `RabbitMq__HostName=rabbitmq` giúp DNS nội bộ của Compose phân giải đúng tới container `rabbitmq-1` trên cổng `5672`.

### 4.3. Vì sao một job có thể bị trùng khi mất phản hồi ở PT1 và `Idempotency-Key` giải quyết thế nào?
Khi mất phản hồi sau khi xử lý, client thử lại có thể khiến backend tạo thêm bản ghi nếu không có khóa định danh yêu cầu. `Idempotency-Key` giúp backend nhận diện yêu cầu đã xử lý trước đó và trả lại kết quả cũ thay vì tạo trùng.

## 5. Bài tập cộng điểm (BT3 & BT4)

- **BT3 – Retry backoff & `restart: on-failure` ([BT3.png](anh/BT3.png)):** Đã thêm `restart: on-failure` cho các dịch vụ trong `EduSubmitCompose/compose.yaml` và cài đặt retry backoff (`1, 2, 4, 8, 16s` + jitter `0–500ms`) ở `src/Grading.Worker/Program.cs:32`. Khi dừng `rabbitmq`, xóa/tạo lại `grading-worker-1`, log ghi nhận `[dtc245200078] RabbitMQ chua san sang (lan 1/5): None of the specified endpoints were reachable. Thu lai sau 1312ms...`; bật lại `rabbitmq`, hệ thống phục hồi `Up`. *(Ghi chú: chưa bổ sung riêng kịch bản kiểm chứng `503` + đánh dấu `Failed` tại `Submission.Api`.)*
- **BT4 – `Analytics.Worker` ([B7.png](anh/B7.png)):** Đã thêm `src/Analytics.Worker`, `docker/Analytics.Worker.Dockerfile` và service `analytics-worker` (`edusubmit/analytics-worker:bai8`) trong `compose.yaml` mà không sửa `Grading.Worker`. Trong RabbitMQ Management UI (`http://localhost:15672` → **Exchanges** → `edusubmit.submission.events` → **Bindings**), queue `edusubmit.analytics.submissions` đã bind với routing key `#` cạnh `edusubmit.notifications.submission-graded`.

```powershell
docker compose up -d --build analytics-worker
docker compose logs --tail=20 analytics-worker
```

## 6. Quy ước Git, Commit & Cấu trúc thư mục cuối cùng

### 6.1. Commit gợi ý & tệp đưa lên GitHub (Phụ lục 2)
- Không đưa `bin/`, `obj/` lên GitHub (đã có `.gitignore`). **Có đưa** tệp `.env` (chứa MSSV).
- Các mốc commit tham chiếu: `01` tạo solution, `03` WebApi gọi Backend (B1), `04` cấu hình phân lớp, `05` health check, `06` Backend đầy đủ, `07` Dockerfile, `08` compose (B2), `09` retry (B3), `10` POST + Idempotency-Key, `11` quan sát, `E1` chép code Bài 7, `E2` `/health`, `E3` Dockerfile, `E4` compose, `E5` chạy (B4), `E6` máy khách (B5), `E7` `requests.http` (B6), `BT3`/`BT4` mở rộng, `PT` ảnh phá thử & `README.md`.

### 6.2. Cấu trúc thư mục cuối cùng (Phụ lục 4 + mở rộng BT4)

```text
Bai8\
├── OpsDemo\
│   ├── OpsDemo.sln  compose.yaml  .env  .dockerignore  .gitignore  requests.http
│   └── src\
│       ├── Shared\StudentInfo.cs
│       ├── WebApi\        Program.cs  WebApi.csproj  appsettings.json  Dockerfile  Properties\launchSettings.json
│       └── BackendWorker\ Program.cs  BackendWorker.csproj  appsettings.json  Dockerfile  Properties\launchSettings.json
├── EduSubmitCompose\
│   ├── EventDrivenNotificationSystem.sln  compose.yaml  .env  .dockerignore  .gitignore  requests.http
│   ├── docker\
│   │   ├── Submission.Api.Dockerfile  Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile  Analytics.Worker.Dockerfile  Submission.RealtimeClient.Dockerfile
│   └── src\
│       ├── EduSubmit.Contracts  Submission.Api  Notification.Api
│       ├── Grading.Worker  Analytics.Worker  Submission.RealtimeClient
├── anh\
│   ├── B1.png ... B7.png  BT3.png
│   └── PT1a.png  PT1b.png  PT2a.png  PT2b.png  PT3a.png  PT3b.png  PT4.png
└── README.md
```

## 7. Dọn dẹp

```powershell
docker compose down
docker compose ps -a
```