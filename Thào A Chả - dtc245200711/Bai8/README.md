# Bài 8 – Vận hành hệ thống phân tán: Docker Compose, quan sát và xử lý lỗi

- **Sinh viên:** Thào A Chả
- **MSSV:** `dtc245200711`
- **4 số cuối MSSV:** `0711` (mã job / mã bài nộp bắt đầu từ `71101`)
- **Hostname RabbitMQ:** `rmq-dtc245200711`

## Cấu trúc thư mục

- `OpsDemo/`: 2 dịch vụ (`WebApi`, `BackendWorker`) minh họa cấu hình phân lớp, health check (`/health`, `/health/ready`), Dockerfile 2 giai đoạn, `compose.yaml`, retry (Polly), `Idempotency-Key`, và dừng êm (`SIGTERM`).
- `EduSubmitCompose/`: Hệ thống EduSubmit từ Bài 7 đưa vào Docker Compose (`Submission.Api`, `Notification.Api`, `Grading.Worker`, `Analytics.Worker`, `Submission.RealtimeClient`, `rabbitmq:3-management`), kèm `/health`, 5 Dockerfile và `compose.yaml`.
- `anh/`: Ảnh minh chứng `B1.png`–`B7.png` và `PT1a.png`, `PT1b.png`, `PT2a.png`, `PT2b.png`, `PT3a.png`, `PT3b.png`, `PT4.png`.

## Cách chạy nhanh

### 1. OpsDemo
```powershell
cd OpsDemo
docker compose up -d --build
docker compose ps
```
Kiểm tra bằng `OpsDemo/requests.http`, sau đó tắt: `docker compose down`.

### 2. EduSubmitCompose
```powershell
cd EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
```
Trang quản trị RabbitMQ: `http://localhost:15672` (`guest` / `guest`). Kiểm tra bằng `EduSubmitCompose/requests.http`, sau đó tắt: `docker compose down`.

## Kết quả kiểm thử (B1–B7)

| Ảnh | Nội dung | Kết quả quan sát thực tế |
| --- | --- | --- |
| `B1.png` | OpsDemo O3: 2 terminal `dotnet run` + ca 4 | `WebApi` (`DESKTOP-BI2C7FH`) gọi `BackendWorker` (`DESKTOP-BI2C7FH`, `processId: 7568`), trả `200 OK`, `calls: 1`, `elapsedMs: 419`. |
| `B2.png` | OpsDemo O8: `docker compose ps` + `/api/config` | 2 container `opsdemo-dtc245200711-webapi-1` (`5000->8080`) và `backendworker-1` (`5100->8080`) đều `(healthy)`. `/api/config` trả `runMode: "docker-compose"`, `backendUrl: "http://backendworker:8080"`, `machine: "ab6f72cda016"`. |
| `B3.png` | OpsDemo O9: Retry che 2 lần lỗi 503 | Bật `fail` 2 lần (ca 5), gọi `GET /api/status` (ca 6): `WebApi` tự thử lại 2 lần và thành công ở lần thứ 3 (`200 OK`, `calls: 3`, `elapsedMs: 1859`). |
| `B4.png` | EduSubmit E5: `docker compose ps` | 5 container `edusubmit-dtc245200711-*` đều `Up`; `rabbitmq`, `submission-api` (`5200->8080`), `notification-api` (`5300->8080`) đạt `(healthy)`; `grading-worker` và `analytics-worker` chạy nội bộ không mở port. |
| `B5.png` | EduSubmit E6: `realtime-client` + RabbitMQ | `realtime-client` kết nối SignalR `http://notification-api:8080/hubs/submissions`, nộp `submission 71101` và nhận `score=8`. Trang quản trị hiện node `rabbit@rmq-dtc245200711` và các kết nối mang MSSV `dtc245200711`. |
| `B6.png` | EduSubmit E7: `requests.http` ca 1–8 | Ca 1, 2 trả `200 Healthy`; ca 3 trả `machine: "38e7548b5e9b"`; ca 4 trả `202 Processing` (`71102`); ca 5 trả `200 Graded` (`score: 8`); ca 6 vẫn `Processing` đúng thiết kế Bài 7; ca 7 trả `404`; ca 8 trả `400`. |
| `B7.png` | Bài tập cộng điểm BT4: `Analytics.Worker` | Exchange `edusubmit.submission.events` có binding tới `edusubmit.analytics.submission-events` (`submission.received`, `submission.graded`). Log `analytics-worker` ghi nhận `da nhan 2 bai, da cham 2 bai`. |

## Phá thử có kiểm soát (PT1–PT4)

| Ca | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích |
| --- | --- | --- | --- |
| **PT1a** (`PT1a.png`) | Khi bật `lose-reply` và gửi `POST /api/jobs` **không** có `Idempotency-Key`, `WebApi` nhận 500 nên sẽ retry và `BackendWorker` sẽ tạo 2 task trùng cho cùng 1 job. | `BackendWorker` xử lý task `#1` (`jobId: 71101`) rồi trả `500` giả lập mất phản hồi; `WebApi` retry và `BackendWorker` tạo thêm task `#2` cũng cho `jobId: 71101`. `GET /api/tasks` có `count: 2` đều của `71101`. | Thuộc dạng lỗi **mất phản hồi sau khi xử lý**. `WebApi` không biết server đã làm xong nên retry; vì không có `Idempotency-Key`, thao tác không lũy đẳng dẫn đến thực hiện trùng lặp 2 lần. |
| **PT1b** (`PT1b.png`) | Khi bật `lose-reply` và gửi `POST /api/jobs` **có** `Idempotency-Key`, lần retry sẽ được nhận diện trùng khóa và không tạo thêm task mới. | `jobId: 71102` với `Idempotency-Key: dtc245200711-bai-01` bị mất phản hồi ở lần đầu; khi `WebApi` retry, `BackendWorker` nhận ra khóa trùng, trả `200 OK` với `"replay": true` và chỉ có 1 task `#3` cho `71102` (`count: 3`). | `Idempotency-Key` giúp `BackendWorker` lưu ánh xạ khóa → kết quả. Khi nhận lại yêu cầu có cùng khóa, server trả kết quả cũ thay vì tạo mới, đảm bảo tính **lũy đẳng** khi retry. |
| **PT2** (`PT2a.png`, `PT2b.png`) | Dừng `grading-worker` thì API nộp bài vẫn nhận bài, máy khách chờ quá giờ, job nằm lại trong hàng đợi bền `edusubmit.grading.jobs`; bật lại worker sẽ chấm hết theo thứ tự. | `PT2a`: `realtime-client` nộp `71103` (`Processing`) rồi hết 15 giây chờ (`Qua thoi gian cho thong bao SubmissionGraded.`). Gửi thêm 2 bài (`71104`, `71105`); hàng đợi `edusubmit.grading.jobs` (`Durable: True`) giữ job với `Consumers: 0`. `PT2b`: khi `start grading-worker`, worker chấm lần lượt `71103` (`score=8`), `71104` (`score=6`), `71105` (`score=6`). | Đây là **lỗi một phần**: `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn sống. Nhờ hàng đợi bền (`durable: true`) và tin nhắn bền (`Persistent = true`), bài nộp không mất và được chấm đúng thứ tự khi worker hoạt động lại. |
| **PT3** (`PT3a.png`, `PT3b.png`) | Dừng `rabbitmq` thì `/health` của API vẫn `200 Healthy`, nhưng nộp bài mới không gửi được job vào broker. Khi bật lại RabbitMQ, hệ thống hoạt động bình thường với bài nộp mới. | `PT3a`: `GET /health` trả `200 Healthy`; ca 9 (`POST /api/submissions`) đánh dấu `Submission 71106` là `Failed` và trả `503` (`BrokerUnreachableException`). `PT3b`: sau khi `start rabbitmq`, `realtime-client` nộp `71107` và nhận `score=8` qua SignalR. | RabbitMQ là **phụ thuộc chung** của cả hệ thống. `/health` chỉ kiểm tra tiến trình web còn sống (liveness), không kiểm tra kết nối tới RabbitMQ. Nhờ xử lý lỗi ở BT3, `Submission.Api` báo rõ `503` thay vì văng lỗi `500` không kiểm soát. |
| **PT4** (`PT4.png`) | Đổi `RabbitMq__HostName` của `grading-worker` sang `localhost` sẽ làm worker không kết nối được RabbitMQ vì `localhost` trong container là chính container đó. | `grading-worker` ghi log `Ket noi RabbitMQ (localhost) that bai lan 1..4: BrokerUnreachableException` với thời gian chờ tăng dần (`1432 ms`, `2325 ms`, `4202 ms`, `8569 ms`). Sau khi sửa lại `rabbitmq`, worker chạy `Up` bình thường. | Trong Docker Compose, mỗi container là một máy riêng nên `localhost` chỉ trỏ về chính container `grading-worker`. Bài 7 chạy tay trên cùng máy thật nên `localhost` chạy được; trong Compose phải dùng tên service `rabbitmq`. |

## Bài tập cộng điểm (BT3 & BT4)

- **BT3 (Chịu lỗi RabbitMQ):**
  - `Grading.Worker` thử kết nối lại RabbitMQ theo backoff tăng dần (`1, 2, 4, 8` giây) kèm jitter ngẫu nhiên khi khởi động.
  - `compose.yaml` thêm `restart: on-failure` cho các dịch vụ .NET.
  - `Submission.Api` bắt ngoại lệ khi publish thất bại, đánh dấu submission là `Failed` và trả `503 Service Unavailable` kèm thông báo lỗi rõ ràng.
- **BT4 (Thêm dịch vụ `Analytics.Worker`):**
  - Thêm `docker/Analytics.Worker.Dockerfile` và service `analytics-worker` vào `compose.yaml` mà không sửa code `Grading.Worker`.
  - Exchange `edusubmit.submission.events` có đủ binding cho cả `edusubmit.notifications.submission-graded` và `edusubmit.analytics.submission-events` (thể hiện ở `B7.png`).
