# Bài 8 – Vận hành hệ thống phân tán (.NET 10 + Docker Compose)

- **Họ và tên**: Lý Huy Hiệu
- **MSSV**: `dtc245200767`
- **4 số cuối MSSV**: `0767` (mã job / submission bắt đầu từ `76701`)
- **Môi trường**: Windows PowerShell, .NET SDK `10.0.403`, Docker `29.10.2` (Client & Server)
- **Ghi chú Phần 3**: Không tìm thấy thư mục `Bai7\EventDrivenNotificationSystem` trên máy nên `EduSubmitCompose` được khởi tạo lại đúng chuẩn hợp đồng Bài 7/Bài 8 (`edusubmit.grading.jobs`, `edusubmit.submission.events`, SignalR `/hubs/submissions`, `RabbitMq__HostName` / `RabbitMq:HostName`).

---

## 1. Cấu trúc thư mục

```text
Lý Huy Hiệu - dtc245200767\Bai8\
├── OpsDemo\                  # Phần 2 – 2 dịch vụ HTTP + resilience + Idempotency-Key
│   ├── OpsDemo.slnx
│   ├── compose.yaml          # name: opsdemo-dtc245200767
│   ├── .env                  # MSSV=dtc245200767 (CÓ theo dõi trong Git)
│   ├── .dockerignore
│   ├── .gitignore            # bỏ bin/, obj/, giữ !.env
│   ├── requests.http         # 18 ca kiểm thử
│   └── src\
│       ├── Shared\StudentInfo.cs
│       ├── WebApi\           # Program.cs (O10), Dockerfile, appsettings.json
│       └── BackendWorker\    # Program.cs (O6), Dockerfile, appsettings.json
├── EduSubmitCompose\         # Phần 3 – EduSubmit trong Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml          # name: edusubmit-dtc245200767
│   ├── .env                  # MSSV=dtc245200767 (CÓ theo dõi trong Git)
│   ├── .dockerignore
│   ├── .gitignore            # bỏ bin/, obj/, giữ !.env
│   ├── requests.http         # 9 ca kiểm thử
│   ├── docker\               # 4 Dockerfile đa giai đoạn
│   └── src\                  # EduSubmit.Contracts, Submission.Api, Notification.Api,
│                             # Grading.Worker, Submission.RealtimeClient
├── anh\                      # Chứa ảnh chụp thủ công (B1–B6, PT1a–PT4)
└── README.md
```

---

## 2. Kết quả kiểm chứng OpsDemo (Phần 2)

| Mốc | Ca kiểm thử | Kết quả thực tế |
|---|---|---|
| O1 | `dotnet build` | `0 Warning(s), 0 Error(s)` |
| O3 | `GET /api/status` (chạy tay) | `HTTP 200`, `elapsedMs: 46`, cùng máy `DESKTOP-DRPONJD`, `student: "dtc245200767"` |
| O4-1 | Cấu hình mặc định | `runMode: "appsettings.json"` |
| O4-2 | Biến `$env:DEMO_RunMode="bien-moi-truong"` | `runMode: "bien-moi-truong"` |
| O4-3 | Thêm `--RunMode=dong-lenh` | `runMode: "dong-lenh"` (dòng lệnh ưu tiên cao nhất) |
| O5-1/O5-2 | `/health` (BE, Web) & `/health/ready` | Đều `200 Healthy` |
| O5-3 | Tắt BackendWorker | `/health` = `Healthy [200]`; `/health/ready` = `Unhealthy [503]` |
| O6-2 | Bật `fail x2` (chưa có retry) | Lần 1: `HTTP 503`, Lần 2: `HTTP 503`, Lần 3: `HTTP 200` |
| O8-2 | `docker compose ps` | `opsdemo-dtc245200767-backendworker-1` (`healthy`, `5100:8080`), `opsdemo-dtc245200767-webapi-1` (`healthy`, `5000:8080`) |
| O8-3 | `GET /api/config` (Docker) | `runMode: "docker-compose"`, `backendUrl: "http://backendworker:8080"`, `machine: "d1af6a607316"` |
| O8-4 | `GET /api/status` (Docker) | `webapi: "d1af6a607316"`, `backend: "d4ed2cb36460"` (2 container riêng), `processId: 1`, `elapsedMs: 68` |
| O9-1 | Bật `fail x2` (có retry) | `HTTP 200`, `elapsedMs: 2112`, `calls: 4`; log `Thu lai lan 1 sau 970 ms (HTTP 503)`, `Thu lai lan 2 sau 1023 ms (HTTP 503)` |
| O9-3 | Bật `slow 3000ms x1` | `HTTP 200`, `elapsedMs: 2232`, `calls: 6`; log `Thu lai lan 1 sau 211 ms (TimeoutRejectedException)` |
| O9-4 | Bật `fail x10` | `HTTP 503`, `detail: "Da thu toi da 4 lan trong 4915 ms. Loi cuoi: HttpRequestException"` (đã thử lại 3 lần sau 431 ms, 1863 ms, 2610 ms) |
| O9-5 | `DELETE /admin/fault` | `HTTP 204` |
| O10-1 | Ca 18 `POST /api/jobs` bình thường | `HTTP 201`, `jobId: 76701`, `taskNo: 1`, `replay: false`, `elapsedMs: 138` |
| O10-3 | Ca 17 JSON hỏng | `HTTP 400` |
| O11-1 | `docker compose stop backendworker` | Log: `[dtc245200767] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 4 task. Tam biet!` |
| O11-2 | `docker compose kill backendworker` | `Exited (137) Less than a second ago` |
| O11-3 | `docker stats --no-stream` | `webapi-1`: `33.38MiB`, `backendworker-1`: `28.18MiB` |
| O11-4 | `docker images` | `opsdemo-dtc245200767-webapi`: `343MB`, `opsdemo-dtc245200767-backendworker`: `342MB` (so với `sdk:10.0` `1.3GB`) |

---

## 3. Kết quả kiểm chứng EduSubmitCompose (Phần 3)

| Mốc | Ca kiểm thử | Kết quả thực tế |
|---|---|---|
| E1–E2 | `dotnet build` | `0 Error(s)` (2 cảnh báo `NU1903` trên `SignalR.Common 10.0.0`) |
| E5-2 | `docker compose ps` | 4 container `Up`, 3 `(healthy)`: `rabbitmq` (`5672`, `15672`), `submission-api` (`5200`), `notification-api` (`5300`), `grading-worker` (không mở `ports`) |
| E6-1 | `docker compose run --rm realtime-client` | Kết nối `http://notification-api:8080/hubs/submissions`, nộp `76701` (`Processing`), sau 2s nhận `SignalR: submission 76701 da cham xong, score=8` |
| E6-2/E6-3 | RabbitMQ Management API | Node `rabbit@rmq-dtc245200767`; Connections: `Submission.Api-dtc245200767`, `Notification.Api-dtc245200767`, `Grading.Worker-dtc245200767` |
| E7 Ca 1–2 | `/health` (2 API) | `HTTP 200 Healthy` |
| E7 Ca 3 | `GET http://localhost:5300/` | `HTTP 200 {"service":"Notification.Api (Bai 8)","student":"dtc245200767","machine":"d2a9f0d29faf"}` |
| E7 Ca 4 | `POST /api/submissions` | `HTTP 202`, `submissionId: 76702`, `status: "Processing"` |
| E7 Ca 5 | `GET /api/submissions/76702/notifications` | `HTTP 200`, `score: 8`, `status: "Graded"` |
| E7 Ca 6 | `GET /api/submissions/76702` | `HTTP 200`, `status: "Processing"` (đúng thiết kế bất đồng bộ Bài 7) |
| E7 Ca 7 | `GET /api/submissions/99999` | `HTTP 404` |
| E7 Ca 8 | JSON hỏng | `HTTP 400` |

---

## 4. Kết quả Phá thử PT1–PT4 (Phần 4)

### PT1 – OpsDemo: Backend xử lý xong nhưng "mất phản hồi" (`lose-reply`)

| Ca | Dự đoán | Kết quả thực tế |
|---|---|---|
| **PT1a** (Ca 12 + Ca 13 – không có `Idempotency-Key`) | Backend đã tạo task nhưng trả 500 giả lập mất phản hồi; WebApi thấy 500 sẽ retry nên có khả năng tạo **trùng** task cho cùng `jobId`. | - Phản hồi Ca 13: `HTTP 201`, `jobId: 76702`, `elapsedMs: 1027`, `taskNo: 3`, `replay: false`.<br>- Log WebApi: `Thu lai lan 1 sau 1012 ms. Ly do: HTTP 500`.<br>- Log Backend: tạo `task #2` cho `job=76702` -> trả 500 giả lập -> nhận lại -> tạo tiếp `task #3` cho `job=76702`.<br>- Ca 16: `count: 3`, **job `76702` xuất hiện 2 lần** (`taskNo: 2` và `taskNo: 3`). |
| **PT1b** (Ca 14 + Ca 15 – có `Idempotency-Key: dtc245200767-bai-01`) | WebApi vẫn retry khi nhận 500 và gửi kèm header `Idempotency-Key`; Backend nhận ra khóa đã tồn tại nên trả lại task cũ, không tạo bản sao. | - Phản hồi Ca 15: `HTTP 200`, `jobId: 76703`, `idempotencyKey: "dtc245200767-bai-01"`, `elapsedMs: 652`, `taskNo: 4`, `replay: true`.<br>- Log WebApi: `Thu lai lan 1 sau 642 ms. Ly do: HTTP 500`.<br>- Log Backend: tạo `task #4` -> trả 500 giả lập -> nhận lại trùng khóa `dtc245200767-bai-01` -> trả lại `task #4 (TRUNG KHOA - tra lai ket qua cu)`.<br>- Ca 16 (sau 6s): `count: 4`, **job `76703` chỉ có duy nhất 1 task (`taskNo: 4`)**, cả 4 task đều `done: true`. |

**Giải thích**: `lose-reply` mô phỏng lỗi *bỏ sót khi gửi (send-omission)*: phía server đã thực thi xong nghiệp vụ nhưng phản hồi HTTP bị mất/lỗi 500 trên đường về. `AddStandardResilienceHandler` mặc định retry cả phương thức `POST`, vì thế khi không có khóa định danh (PT1a), retry gây ra **tác dụng phụ trùng lặp** (`task #2` và `#3` cùng `jobId 76702`). Khi dùng `Idempotency-Key` (PT1b), thao tác `POST` trở nên **lũy đẳng (idempotent)**: retry trả lại đúng kết quả cũ (`replay: true`, mã `200`) mà không sinh thêm dữ liệu trùng.

---

### PT2 – EduSubmit: Dừng `grading-worker`

- **Dự đoán**: `Submission.Api` và `Notification.Api` vẫn hoạt động và nhận bài mới; máy khách chờ quá 15s sẽ hết giờ; message được giữ an toàn trong queue bền `edusubmit.grading.jobs` và sẽ được chấm hết theo thứ tự khi worker bật lại.
- **Kết quả thực tế**:
  1. `docker compose stop grading-worker`.
  2. `docker compose run --rm --no-deps realtime-client`: nộp thành công `76703` (`status=Processing`), sau 15 giây in `[04:19:59] HET GIO CHO (15 giay): chua nhan duoc ket qua cham cho submission 76703!`.
  3. Gửi Ca 4 thêm 2 lần: đều `HTTP 202 Processing` (`76704`, `76705`).
  4. Kiểm tra queue `edusubmit.grading.jobs`: `Durable=True | Messages=3 | Ready=3 | Unacked=0 | Consumers=0`.
  5. `docker compose start grading-worker`: sau 10s, log worker chấm đủ cả 3 bài theo đúng thứ tự FIFO:
     - `[04:20:06]–[04:20:08]`: `#76703` (`score=8`)
     - `[04:20:08]–[04:20:10]`: `#76704` (`score=8`)
     - `[04:20:10]–[04:20:12]`: `#76705` (`score=8`)
- **Giải thích**: Đây là *lỗi một phần (partial failure)*. Nhờ giao tiếp bất đồng bộ qua **hàng đợi bền (durable queue)** + message persistent, `Submission.Api` vẫn nhận bài bình thường và **không mất bất kỳ bài nộp nào**. Khi worker phục hồi, nó đọc lại 3 message còn nằm sẵn trong queue theo thứ tự và hoàn tất việc chấm.

---

### PT3 – EduSubmit: Dừng `rabbitmq`

- **Dự đoán**: RabbitMQ là phụ thuộc dùng chung; khi tắt nó, `POST /api/submissions` sẽ lỗi vì không publish được job, nhưng `/health` của API vẫn báo `Healthy` vì chỉ kiểm tra tiến trình HTTP. Khi bật lại RabbitMQ, các dịch vụ có `AutomaticRecoveryEnabled = true` sẽ tự kết nối lại.
- **Kết quả thực tế**:
  1. `docker compose stop rabbitmq`.
  2. Ca 9 (`POST /api/submissions`): trả **`HTTP 500`** (nhưng bản ghi `76706` đã được lưu trong bộ nhớ trước bước publish). Ca 1 (`GET /health`): vẫn trả **`HTTP 200 Healthy`**.
  3. `docker compose ps -a`: `edusubmit-dtc245200767-rabbitmq-1` là `Exited (0)`, trong khi `submission-api` và `notification-api` vẫn `Up (healthy)`, `grading-worker` vẫn `Up`.
  4. `docker compose start rabbitmq`, chờ 28s: cả 3 dịch vụ tự động kết nối lại thành công.
  5. Chạy `docker compose run --rm realtime-client`: nộp bài `76707` và nhận điểm `score=8` sau 2 giây.
  6. Kiểm tra Ca 6 với mã `76706` (nộp lúc RabbitMQ tắt): `HTTP 200`, trạng thái vẫn bị kẹt ở **`"status":"Processing"`** (chưa từng được gửi sang queue nên worker không bao giờ chấm).
- **Giải thích**: RabbitMQ là **phụ thuộc chung (shared dependency)**. Endpoint `/health` (liveness) chỉ xác nhận tiến trình web còn sống, không kiểm tra kết nối broker, nên Docker vẫn hiển thị `healthy`. Việc bài `76706` bị kẹt ở `Processing` cho thấy hạn chế của bản nền khi chưa bắt lỗi publish để đánh dấu `Failed` và trả `503` (cải tiến thuộc BT3).

---

### PT4 – EduSubmit: Đặt sai `RabbitMq__HostName: localhost` cho `grading-worker`

- **Dự đoán**: Trong container Linux, `localhost` trỏ về chính container `grading-worker` chứ không phải container `rabbitmq`, nên worker sẽ không kết nối được cổng `5672` và thoát lỗi.
- **Kết quả thực tế**:
  - Đổi tạm `RabbitMq__HostName: localhost` trong `compose.yaml`, chạy `docker compose up -d` và chờ 5s.
  - `docker compose ps -a`: `edusubmit-dtc245200767-grading-worker-1` ở trạng thái **`Exited (139) 4 seconds ago`**.
  - Log `grading-worker`:
    ```text
    [dtc245200767] Grading.Worker bat dau tren may 6bffe29eb111, RabbitMQ=localhost
    Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable
     ---> RabbitMQ.Client.Exceptions.ConnectFailureException: Connection failed, host 127.0.0.1:5672
     ---> System.Net.Sockets.SocketException (111): Connection refused
    ```
  - **Đã sửa lại `RabbitMq__HostName: rabbitmq`**, chạy lại `docker compose up -d`, xác nhận `edusubmit-dtc245200767-grading-worker-1` đã `Up` và log kết nối `RabbitMQ=rabbitmq`, sau đó chạy `docker compose down` để dọn gọn môi trường.
- **Giải thích**: Ở Bài 7, mọi tiến trình chạy chung trên máy thật nên `localhost` trỏ đúng vào cổng `5672` đã publish. Trong Docker Compose, mỗi container là một mạng loopback tách biệt nên phải dùng **tên service (`rabbitmq`)** để DNS nội bộ của Compose phân giải đúng địa chỉ container RabbitMQ.

---

## 5. Danh sách ảnh chụp thủ công cần bổ sung vào `Bai8\anh\`

| Tên tệp ảnh | Nội dung cần thấy (kèm đồng hồ Windows) |
|---|---|
| `B1.png` | 2 terminal `dotnet run` (`BackendWorker`, `WebApi`) + phản hồi Ca 4 (`200`, `"student":"dtc245200767"`) |
| `B2.png` | `docker compose ps` (`OpsDemo`: 2 container `healthy` tên `opsdemo-dtc245200767-...`) + Ca 3 (`"runMode":"docker-compose"`) |
| `B3.png` | Phản hồi Ca 6 (`200`, `elapsedMs > 1000`) + log `docker compose logs -f webapi` thấy `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200767]` |
| `B4.png` | `docker compose ps` (`EduSubmitCompose`: 4 container `edusubmit-dtc245200767-...`, 3 `healthy`, thấy cột `PORTS`) |
| `B5.png` | Terminal `docker compose run --rm realtime-client` nhận điểm + RabbitMQ UI (`http://localhost:15672`) tab `Connections` thấy tên kết nối mang `dtc245200767` và góc phải `rabbit@rmq-dtc245200767` |
| `B6.png` | VS Code: `EduSubmitCompose/requests.http` bên trái + phản hồi Ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200767"`) bên phải |
| `PT1a.png` | Phản hồi Ca 13 + Ca 16 (không khóa: 1 job bị tạo 2 task) |
| `PT1b.png` | Phản hồi Ca 15 + Ca 16 (có `Idempotency-Key: dtc245200767-bai-01`: `replay: true`, chỉ 1 task) |
| `PT2a.png` | Terminal `realtime-client --no-deps` hết giờ + RabbitMQ tab `Queues` hàng `edusubmit.grading.jobs` (`Ready`, `Consumers=0`) |
| `PT2b.png` | Log `grading-worker` sau khi `start` lại (chấm bù các bài theo thứ tự kèm giờ) |
| `PT3a.png` | Phản hồi Ca 9, Ca 1 (`Healthy`) và bảng `docker compose ps` khi `rabbitmq` đã dừng |
| `PT3b.png` | Nộp bài mới thành công sau khi bật lại `rabbitmq` |
| `PT4.png` | Dòng sửa `RabbitMq__HostName: localhost` + `docker compose ps -a` (`Exited`) + log `Connection refused` |
