# Bài 8 – Vận hành hệ thống phân tán: Docker Compose, quan sát và xử lý lỗi

## 1. Thông tin sinh viên & môi trường

| Mục | Thông tin |
|---|---|
| Họ tên | Trịnh Ngọc Tường |
| MSSV | `dtc245200211` |
| Lớp | CNTTK23E |
| Mã bắt đầu job / bài nộp (`IdBase`) | `21100` (bắt đầu từ `21101`) |
| Môi trường | Windows PowerShell, .NET SDK `10.0.405`, Docker `29.9.3` |
| Ngày thực hiện | `30/12/2026` |

## 2. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                    # Phần 2: 2 dịch vụ nhỏ (WebApi -> BackendWorker)
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env                    # MSSV=dtc245200211
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http           # 18 ca kiểm thử REST Client
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/             # Program.cs (O10), WebApi.csproj, appsettings.json, Dockerfile, launchSettings.json
│       └── BackendWorker/      # Program.cs (O6), BackendWorker.csproj, appsettings.json, Dockerfile, launchSettings.json
├── EduSubmitCompose/           # Phần 3: EduSubmit (Bài 7) trong Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml
│   ├── .env                    # MSSV=dtc245200211
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http           # 9 ca kiểm thử REST Client
│   ├── docker/                 # 4 Dockerfile (2 API dùng aspnet:10.0, worker & client dùng runtime:10.0)
│   └── src/                    # EduSubmit.Contracts, Submission.Api, Notification.Api, Grading.Worker, Submission.RealtimeClient, Analytics.Worker
├── anh/                        # B1–B6, PT1a–PT1b, PT2a–PT2b, PT3a–PT3b, PT4
└── README.md
```

## 3. Tổng hợp ảnh minh chứng

| Ảnh | Phần / Bước | Nội dung |
|---|---|---|
| [B1.png](anh/B1.png) | Phần 2 – O3 | 2 terminal `dotnet run` (`BackendWorker`, `WebApi`) và phản hồi ca 4 (`200 OK`, `student: "dtc245200211"`). |
| [B2.png](anh/B2.png) | Phần 2 – O8 | `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-dtc245200211-...` và ca 3 (`runMode: "docker-compose"`). |
| [B3.png](anh/B3.png) | Phần 2 – O9 | Phản hồi ca 6 (`200 OK`, `elapsedMs: 1805`) và log `webapi` có `Thu lai lan 1`, `Thu lai lan 2`. |
| [B4.png](anh/B4.png) | Phần 3 – E5 | `docker compose ps` thấy 4 container `edusubmit-dtc245200211-...`, 3 `(healthy)`, đầy đủ cột `PORTS`. |
| [B5.png](anh/B5.png) | Phần 3 – E6 | `docker compose run --rm realtime-client` nhận điểm và tab `Connections` trên RabbitMQ (`rabbit@rmq-dtc245200211`). |
| [B6.png](anh/B6.png) | Phần 3 – E7 | `requests.http` bên trái, phản hồi ca 5 (`200 OK`, `status: "Graded"`, `studentId: "dtc245200211"`) bên phải. |
| [PT1a.png](anh/PT1a.png) | Phần 4 – PT1 | OpsDemo: POST **không có** `Idempotency-Key` khi bật `lose-reply` + danh sách task ca 16. |
| [PT1b.png](anh/PT1b.png) | Phần 4 – PT1 | OpsDemo: POST **có** `Idempotency-Key` khi bật `lose-reply` + danh sách task ca 16. |
| [PT2a.png](anh/PT2a.png) | Phần 4 – PT2 | Dừng `grading-worker`, chạy `realtime-client --no-deps`, nộp thêm bài, xem tab `Queues`. |
| [PT2b.png](anh/PT2b.png) | Phần 4 – PT2 | Log `grading-worker` sau khi `docker compose start grading-worker`. |
| [PT3a.png](anh/PT3a.png) | Phần 4 – PT3 | Dừng `rabbitmq`, gửi ca 9, ca 1 và `docker compose ps`. |
| [PT3b.png](anh/PT3b.png) | Phần 4 – PT3 | Bật lại `rabbitmq`, nộp bài mới thành công. |
| [PT4.png](anh/PT4.png) | Phần 4 – PT4 | Sửa `RabbitMq__HostName: localhost` trong `compose.yaml`, `docker compose ps -a` và log `grading-worker`. |

---

## 4. Phần 2 – `OpsDemo` (Tám kỹ thuật vận hành)

| Kỹ thuật | Bước | Kết quả quan sát thực tế | Giải thích ngắn gọn |
|---|---|---|---|
| Hai tiến trình gọi HTTP | O2–O3 (`B1.png`) | `GET /api/status` trả `200 OK`, `elapsedMs: 282`, `webapi` và `backend.backend` cùng là `LAPTOP-NRIOICJ9`, `processId: 11560`, `calls: 1`. | Hai tiến trình chạy chung một máy thật nên `Environment.MachineName` giống nhau. Gọi qua HTTP mất mili giây và có thể lỗi một phần. |
| Cấu hình phân lớp | O4, O8 (`B2.png`) | `GET /api/config` trả `runMode: "docker-compose"`, `backendUrl: "http://backendworker:8080"`, `machine: "a706fc9c7358"`. | Nguồn nạp sau thắng nguồn nạp trước: `appsettings.json` → `appsettings.{Env}.json` → biến môi trường (`DEMO_`) → đối số dòng lệnh. Nhờ vậy sang Docker không cần sửa code. |
| Health check | O5, O8 (`B2.png`) | Cả 2 container đều đạt trạng thái `(healthy)` trong `docker compose ps`. | `/health` hỏi "tiến trình còn sống không?" (Docker dùng); `/health/ready` hỏi "có làm được việc không?" (kiểm tra thêm phụ thuộc Backend). Image `aspnet:10.0` không có `curl` nên dùng chế độ tự khám `--health`. |
| Dockerfile nhiều giai đoạn | O7 | Tách giai đoạn `build` (`sdk:10.0`) và giai đoạn chạy (`aspnet:10.0`). | Image chạy chỉ giữ bản publish và runtime (~340 MB thay vì ~1,3 GB SDK), giúp gọn nhẹ và tận dụng cache lớp `dotnet restore`. |
| Docker Compose & DNS nội bộ | O8 (`B2.png`, `B3.png`) | Tên container có MSSV (`opsdemo-dtc245200211-webapi-1`, `opsdemo-dtc245200211-backendworker-1`). Trong `B3.png`, `webapi` (`ca01d43a4669`) khác `backend` (`47e81f5d73a1`), `processId: 1`. | Mỗi container là một "máy" riêng trong mạng nội bộ. Tên service `backendworker` được phân giải DNS nội bộ; `depends_on` với `condition: service_healthy` bảo đảm Backend khỏe rồi WebApi mới chạy. |
| Timeout & Retry có backoff + jitter | O9 (`B3.png`) | Bật `fail x 2` (ca 5), gửi ca 6 vẫn trả `200 OK` sau `elapsedMs: 1805`, `calls: 3`. Log `webapi`: `Thu lai lan 1 sau 697 ms. Ly do: HTTP 503` và `Thu lai lan 2 sau 947 ms. Ly do: HTTP 503`. | `AddStandardResilienceHandler` đặt `AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3`, backoff lũy thừa + jitter giúp che lỗi tạm thời mà không làm nghẽn hệ thống. Không đặt `client.Timeout = 5s` vì sẽ cắt ngang chuỗi retry. |
| Lũy đẳng (`Idempotency-Key`) | O10 (`PT1a`, `PT1b`) | `POST /api/jobs` đọc và chuyển tiếp header `Idempotency-Key` sang `POST /api/tasks` của Backend. | Cho phép nhận diện yêu cầu gửi lại để trả về kết quả cũ, tránh tạo bản ghi trùng lặp khi retry. |
| Log có cấu trúc & dừng êm | O6, O11 | Log theo cặp khóa–giá trị (`{Tag}`, `{JobId}`, `{Key}`, `{Calls}`). `docker stop` gửi `SIGTERM` (gọi `StopAsync`, thoát mã `0`); `docker kill` gửi `SIGKILL` (chết ngay, mã `137`). | `StopAsync` giúp xử lý nốt task còn lại trước khi thoát trong khoảng `stop_grace_period: 10s` (`ShutdownTimeout = 8s`). |

---

## 5. Phần 3 – `EduSubmitCompose` (EduSubmit trong Docker Compose)

- Chép toàn bộ mã nguồn Bài 7 sang `EduSubmitCompose/`, giữ nguyên nghiệp vụ và MSSV `dtc245200211`.
- Thêm `/health` và chế độ tự khám `--health` cho `Submission.Api` và `Notification.Api` (kèm tên máy container ở trang chào).
- Viết 4 Dockerfile nhiều giai đoạn trong `docker/`: 2 API dùng `mcr.microsoft.com/dotnet/aspnet:10.0` (có `HEALTHCHECK`), `Grading.Worker` và `Submission.RealtimeClient` dùng `mcr.microsoft.com/dotnet/runtime:10.0`.
- `compose.yaml`:
  - `rabbitmq` (`rabbitmq:3-management`, `hostname: rmq-dtc245200211`, cổng `5672`, `15672`, `healthcheck` dùng `check_port_connectivity`).
  - `submission-api` (cổng `5200:8080`), `notification-api` (cổng `5300:8080`), `grading-worker` (không mở cổng ra máy thật), đều đặt `RabbitMq__HostName: rabbitmq` và `depends_on: rabbitmq (condition: service_healthy)`.
  - `realtime-client` gắn `profiles: ["client"]`, truyền địa chỉ bằng tên service (`http://submission-api:8080`, `http://notification-api:8080`).

### Kết quả kiểm thử chính

- **Bước E5 (`B4.png`):** `docker compose ps` hiển thị 4 container `edusubmit-dtc245200211-...` đang `Up`: `rabbitmq`, `submission-api`, `notification-api` đều `(healthy)`; `grading-worker` chỉ `Up` (không có cổng HTTP).
- **Bước E6 (`B5.png`):** `docker compose run --rm realtime-client` kết nối SignalR tới `http://notification-api:8080/hubs/submissions`, nộp `submission 21101` (`status=Processing`), sau 2 giây nhận `SignalR: submission 21101 da cham xong, score=8`. Trên RabbitMQ Management (`rabbit@rmq-dtc245200211`), tab **Connections** hiển thị `Grading.Worker-dtc245200211` và `Notification.Api-dtc245200211`.
- **Bước E7 (`B6.png`):** Ca 4 nộp bài nhận `submissionId: 21102`; ca 5 (`GET {{noti}}/api/submissions/21102/notifications`) trả `200 OK` với `"studentId": "dtc245200211"`, `"score": 8`, `"status": "Graded"`.

---

## 6. Giải thích các câu hỏi trọng tâm ("Vì sao?")

| Câu hỏi | Giải thích |
|---|---|
| Vì sao nạp lại `AddCommandLine(args)` sau `AddEnvironmentVariables("DEMO_")`? | Trong .NET, nguồn cấu hình thêm **sau cùng** sẽ thắng. Nếu chỉ thêm `AddEnvironmentVariables("DEMO_")` thì biến môi trường `DEMO_` sẽ ghi đè cả đối số dòng lệnh, làm sai thứ tự ưu tiên. Nạp lại `AddCommandLine(args)` ở cuối giúp đối số dòng lệnh giữ quyền ưu tiên cao nhất. |
| Vì sao `/health` khác `/health/ready` và phải dùng `--health` thay `curl`? | `/health` dùng `Predicate = _ => false` để chỉ hỏi "tiến trình còn sống không?" (Docker dùng để đánh dấu `healthy`). `/health/ready` chạy thêm kiểm tra nhãn `ready` (gọi `/health` của Backend bằng client `BackendNoRetry`) để hỏi "có làm được việc không?". Image `mcr.microsoft.com/dotnet/aspnet:10.0` không cài sẵn `curl` nên ứng dụng tự gọi `/health` của chính mình khi nhận cờ `--health` và trả mã `0` (khỏe) / `1` (ốm). |
| Vì sao không đặt `client.Timeout = 5s` khi đã dùng `AddStandardResilienceHandler`? | `HttpClient.Timeout` bao trùm **cả chuỗi thử lại** (chờ ~1s + ~2s + ~4s), nên đặt `5s` sẽ cắt ngang retry trước khi thử đủ số lần. Thay vào đó dùng hai đồng hồ riêng: `AttemptTimeout = 2s` cho từng lần thử và `TotalRequestTimeout = 15s` cho toàn bộ chuỗi. |
| Vì sao `Retry` cần backoff lũy thừa + jitter, và khi nào cần `Idempotency-Key`? | Backoff lũy thừa (`~1s, ~2s, ~4s`) giảm tải dần cho dịch vụ đang lỗi; **jitter** cộng/trừ ngẫu nhiên để tránh hàng loạt máy khách thử lại đúng cùng một thời điểm. Khi gặp lỗi mất phản hồi (`lose-reply`), retry `POST` có thể tạo dữ liệu trùng — vì vậy cần `Idempotency-Key` để đảm bảo thao tác có tính **lũy đẳng**. |
| Vì sao `RabbitMQ` dùng `check_port_connectivity` thay vì `ping`? | `ping` chỉ kiểm tra tiến trình RabbitMQ đã sống, **chưa chắc cổng `5672` đã mở để nhận kết nối AMQP**. `check_port_connectivity` thử kết nối thật vào các cổng, nên khi đạt `service_healthy` thì các dịch vụ .NET mới khởi động và kết nối an toàn. |
| Vì sao `docker stop` khác `docker kill`, và vì sao PT2 cần `--no-deps`? | `docker stop` gửi `SIGTERM` để .NET gọi `StopAsync` xử lý nốt task còn lại và thoát mã `0` (dừng êm trong `stop_grace_period: 10s`); `docker kill` gửi `SIGKILL` giết ngay, mã thoát `137`. Ở PT2, `realtime-client` khai báo `depends_on: grading-worker`, nên nếu thiếu `--no-deps`, lệnh `docker compose run` sẽ tự bật lại worker làm hỏng thí nghiệm. |

---

## 7. Phần 4 – Phá thử `PT1`–`PT4`

| Ca | Dự đoán | Thao tác | Kết quả thật (số liệu từ ảnh) | Giải thích & so sánh dự đoán |
|---|---|---|---|---|
| **PT1a** (`PT1a.png`) | Khi Backend đã lưu task nhưng trả `500`, `WebApi` tự retry `POST` nên có thể tạo trùng task nếu không có khóa. | Bật `lose-reply x 1` (ca 12) → gửi `POST /api/jobs` **không có** `Idempotency-Key` (ca 13) → xem `GET /api/tasks` (ca 16). | Log `webapi`: `Thu lai lan 1 sau 634 ms. Ly do: HTTP 500`, sau đó `POST /api/jobs job=21101 key=(khong co) -> Backend 201 sau 868 ms`. Trong `GET /api/tasks` (`count: 3`), **`jobId: 21101` xuất hiện 2 lần** (`taskNo: 1` và `taskNo: 2`). | **Đúng với dự đoán.** Đây là lỗi **bỏ sót khi gửi (send-omission)**: Backend xử lý xong nhưng phản hồi bị mất. `StandardResilienceHandler` mặc định retry cả `POST`. Vì không có `Idempotency-Key`, Backend coi lần thử lại là một yêu cầu mới và tạo task trùng. |
| **PT1b** (`PT1b.png`) | Nếu gửi kèm `Idempotency-Key`, Backend nhận ra yêu cầu lặp lại và không tạo thêm task trùng. | Bật `lose-reply x 1` (ca 14) → gửi `POST /api/jobs` **có** `Idempotency-Key: dtc245200211-bai-01` (ca 15) → xem `GET /api/tasks` (ca 16). | Log `webapi`: `Thu lai lan 1 sau 554 ms. Ly do: HTTP 500`, sau đó `POST /api/jobs job=21103 key=dtc245200211-bai-01 -> Backend 200 sau 565 ms`. Trong `GET /api/tasks`, **`jobId: 21103` chỉ có đúng 1 task** (`taskNo: 4`, `done: false`). | **Đúng với dự đoán.** Nhờ header `Idempotency-Key`, thao tác tạo task đạt tính **lũy đẳng (idempotent)**: lần gọi lại không tạo task mới mà trả lại kết quả cũ (`200 OK` thay vì `201 Created`). |
| **PT2** (`PT2a.png`, `PT2b.png`) | Dừng worker thì API vẫn nhận bài, bài nộp nằm chờ trong RabbitMQ; bật lại worker thì các bài chờ sẽ được chấm. | `docker compose stop grading-worker` → `docker compose run --rm --no-deps realtime-client` → gửi thêm 2 lần ca 4 → xem tab `Queues` → `docker compose start grading-worker` và xem log. | `realtime-client` nộp `21103` (`status=Processing`), sau 15 giây báo `Qua thoi gian cho thong bao SubmissionGraded.` Tab `Queues` thấy hàng `edusubmit.grading.jobs` (cờ `D` durable) có **`Ready = 3`, `Unacked = 0`, `Total = 3`**. Sau khi start lại worker, log chấm lần lượt `21103` (`03:18:30`), `21104` (`03:18:32`), `21105` (`03:18:34`), đều `score=8`. | **Đúng với dự đoán.** Đây là **lỗi một phần (partial failure)**: `Submission.Api` và `RabbitMQ` vẫn chạy nên người dùng vẫn nộp được bài. Bài nộp **không mất** vì hàng đợi `edusubmit.grading.jobs` là **hàng đợi bền (durable)** và message được đánh dấu `Persistent = true`. Khi worker sống lại, nó chấm đúng thứ tự FIFO các bài đang chờ. Cần cờ `--no-deps` để `compose run` không tự bật lại worker. |
| **PT3** (`PT3a.png`, `PT3b.png`) | RabbitMQ dừng thì nộp bài (ca 9) lỗi, nhưng `/health` (ca 1) vẫn có thể trả `200`. Bật lại RabbitMQ thì nộp bài mới hoạt động lại. | `docker compose stop rabbitmq` → gửi ca 9 và ca 1 → `docker compose ps` → `docker compose start rabbitmq` (chờ ~25–30s) → chạy `realtime-client`. | Trong `PT3a.png`, `docker compose ps` chỉ còn 3 container (`grading-worker`, `notification-api`, `submission-api`), **ca 9 trả `HTTP/1.1 500 Internal Server Error` (sau `4000ms`)**, nhưng **ca 1 (`GET /health`) vẫn trả `HTTP/1.1 200 OK`**. Sau khi bật lại RabbitMQ (`PT3b.png`), `realtime-client` nộp `submission 21108` và nhận điểm `score=8` sau 2 giây. | **Đúng với dự đoán.** RabbitMQ là **phụ thuộc chung** của cả 3 dịch vụ. `/health` chỉ kiểm tra tiến trình web còn sống (không kiểm tra kết nối RabbitMQ), nên vẫn báo `Healthy` dù RabbitMQ đã tắt. Các bài mới sau khi bật lại broker chạy bình thường. |
| **PT4** (`PT4.png`) | Trong container, `localhost` là chính container worker (không có RabbitMQ) nên worker sẽ kết nối thất bại và thoát. | Đổi tạm `RabbitMq__HostName: localhost` trong `compose.yaml` (khối `grading-worker`) → `docker compose up -d` → chờ 5s → `docker compose ps -a` và `docker compose logs grading-worker` → **sửa lại `rabbitmq`**. | Trong `PT4.png`, `docker compose ps -a` cho thấy **`edusubmit-dtc245200211-grading-worker-1` ở trạng thái `Exited (139)`** (3 container kia vẫn `Up (healthy)`), log báo crash tại `Program.cs:line 18` (`CreateConnectionAsync` trong `RabbitMQ.Client`). Đã sửa lại `RabbitMq__HostName: rabbitmq` trong `compose.yaml`. | **Đúng với dự đoán.** Trong Docker, **`localhost` chỉ chính container đó**. Ở Bài 7 chạy tay trên cùng máy thật nên `localhost:5672` trỏ được tới RabbitMQ. Trong Docker Compose phải dùng **tên service** (`rabbitmq`) để DNS nội bộ định tuyến đúng sang container broker. |

---

## 8. Hướng dẫn chạy lại

### OpsDemo (Phần 2)

```powershell
cd OpsDemo
docker compose up -d --build
docker compose ps
# Kiểm thử bằng requests.http (cổng 5000, 5100)
docker compose down
```

### EduSubmitCompose (Phần 3)

```powershell
cd EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
# Kiểm thử bằng requests.http (cổng 5200, 5300) và RabbitMQ Management (http://localhost:15672 - guest/guest)
docker compose down
```
