# Bài 8: Vận hành hệ thống phân tán – Đa tiến trình, Container, Docker Compose, Quan sát và Xử lý lỗi

## 1. Thông tin sinh viên

| Mục | Thông tin |
|---|---|
| **Họ và tên** | Lầu A Của |
| **MSSV** | `dtc245200155` |
| **4 số cuối MSSV** | `0155` (mã job / bài nộp bắt đầu từ `15501`) |
| **Node RabbitMQ** | `rabbit@rmq-dtc245200155` |
| **Tên project Compose** | `opsdemo-dtc245200155` và `edusubmit-dtc245200155` |
| **Môi trường thực hiện** | Windows 11, PowerShell, .NET SDK `10.0.402`, Docker `29.9.1`, Docker Compose `v5.6.0`, `RabbitMQ.Client 7.2.2`, `Microsoft.Extensions.Http.Resilience 11.1.0`, `Microsoft.AspNetCore.SignalR.Client 10.0.15` |

---

## 2. Cấu trúc thư mục nộp bài

```text
Lầu A Của - dtc245200155/Bai8/
├── .gitignore
├── nuget.config
├── OpsDemo/
│   ├── OpsDemo.slnx
│   ├── compose.yaml                  # name: opsdemo-${MSSV}
│   ├── .env                          # MSSV=dtc245200155
│   ├── .dockerignore
│   ├── requests.http                 # 16 ca kiểm thử (có # Mong đợi:)
│   └── src/
│       ├── Shared/StudentInfo.cs     # Mssv = "dtc245200155", JobIdBase = 15500
│       ├── WebApi/                   # :5000 (:8080), Dockerfile multi-stage, --health, /health, /health/ready, Resilience Retry
│       └── BackendWorker/            # :5100 (:8080), Dockerfile multi-stage, --health, /admin/fault, Idempotency-Key, StopAsync
├── EduSubmitCompose/
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml                  # name: edusubmit-${MSSV}, check_port_connectivity, 4 dịch vụ + realtime-client + BT4 analytics-worker
│   ├── .env                          # MSSV=dtc245200155
│   ├── .dockerignore
│   ├── requests.http                 # 9 ca kiểm thử (có # Mong đợi:)
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Submission.RealtimeClient.Dockerfile
│   │   └── Analytics.Worker.Dockerfile   # BT4 (cộng điểm)
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/               # :5200 (:8080), thêm --health & /health
│       ├── Notification.Api/             # :5300 (:8080), thêm --health & /health
│       ├── Grading.Worker/
│       ├── Submission.RealtimeClient/
│       └── Analytics.Worker/             # BT4: nghe submission.graded, tính điểm TB
├── anh/
│   ├── B1.png ... B6.png             # 6 ảnh bắt buộc từng bước
│   ├── PT1a.png, PT1b.png            # Phá thử PT1 (lose-reply & Idempotency-Key)
│   ├── PT2a.png, PT2b.png            # Phá thử PT2 (dừng grading-worker)
│   ├── PT3a.png, PT3b.png            # Phá thử PT3 (dừng rabbitmq)
│   ├── PT4.png                       # Phá thử PT4 (RabbitMq__HostName: localhost)
│   └── BT4.png                       # Bài tập cộng điểm BT4 (Analytics.Worker)
└── README.md
```

---

## 3. Hướng dẫn chạy nhanh

### 3.1. Phần 1 – OpsDemo (8 kỹ thuật vận hành)

```powershell
# Chạy cục bộ 2 tiến trình (Bước 1)
cd "D:\CNTTK23E\Lầu A Của - dtc245200155\Bai8\OpsDemo"
dotnet build OpsDemo.slnx
dotnet run --project src/BackendWorker   # Cửa sổ 1 (:5100)
dotnet run --project src/WebApi          # Cửa sổ 2 (:5000)

# Chạy bằng Docker Compose (Bước 5)
docker compose up -d --build
docker compose ps
docker compose logs -f webapi

# Tắt và giải phóng cổng 5000, 5100
docker compose down
```

### 3.2. Phần 2 – EduSubmitCompose (Đóng gói EduSubmit 7.3 + BT4)

```powershell
cd "D:\CNTTK23E\Lầu A Của - dtc245200155\Bai8\EduSubmitCompose"
dotnet build EventDrivenNotificationSystem.slnx

# Build ảnh và khởi động toàn bộ hệ thống (RabbitMQ healthy rồi mới bật các dịch vụ .NET)
docker compose build
docker compose up -d
docker compose ps

# Chạy máy khách container nộp bài và nhận điểm thời gian thực qua SignalR
docker compose run --rm realtime-client

# Mở giao diện quản trị RabbitMQ: http://localhost:15672 (guest / guest)
# Tắt hệ thống sau khi dùng xong để giải phóng cổng 5200, 5300, 5672, 15672 và RAM
docker compose down
```

---

## 4. Kết quả chạy thực tế và 6 ảnh bắt buộc (B1 – B6)

### 4.1. Tổng hợp kiểm thử thực tế trên máy `dtc245200155`

- **Cấu hình phân lớp (Bước 2 – `GET /api/config`):**
  - Mặc định (`appsettings.json`): `"runMode": "appsettings.json"`
  - Đặt `$env:DEMO_RunMode="bien-moi-truong"`: `"runMode": "bien-moi-truong"`
  - Truyền `-- --RunMode=dong-lenh`: `"runMode": "dong-lenh"`
  - Trong Docker Compose (`DEMO_RunMode=docker-compose`): `"runMode": "docker-compose"`, `"backendUrl": "http://backendworker:8080"`
- **Dừng êm (Graceful Shutdown) & Health Check 2 mức:**
  - Khi chạy `docker compose stop backendworker`, log ghi: `[dtc245200155] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 3 task. Tam biet!`, trạng thái `Exited (0)`.
  - Lúc `backendworker` đang dừng: `GET :5000/health` vẫn trả `200 Healthy` (liveness), nhưng `GET :5000/health/ready` trả `503 Unhealthy` (readiness).
- **OpsDemo (`requests.http` – 16 ca):**
  - Ca 1–4: `/health` (`200`), `/health/ready` (`200`), `/api/config` (`200`, `docker-compose`), `/api/status` (`200`, `71 ms`).
  - Ca 5–6 (`fail × 2`): `GET /api/status` → `200 OK` sau `2685 ms` (`calls: 4`), WebApi thử lại lần 1 (`391 ms`) và lần 2 (`2276 ms`).
  - Ca 7–8 (`slow 3000 ms × 1`): `GET /api/status` → `200 OK` sau `2795 ms` (lần 1 vượt `AttemptTimeout = 2s` → retry thành công).
  - Ca 9–10 (`fail × 10`): `GET /api/status` → `503 Service Unavailable` sau `3684 ms` (`Da thu toi da 4 lan nhung Backend van loi`).
  - Ca 11: Reset lỗi về `none` (`200 OK`).
  - Ca 12–16: Xem chi tiết **PT1a / PT1b** ở Mục 5.
- **EduSubmitCompose (`requests.http` – 9 ca):**
  - Ca 1 (`GET :5200/health`): `200 Healthy`
  - Ca 2 (`GET :5300/health`): `200 Healthy`
  - Ca 3 (`GET :5300/`): `200 OK` (`"student": "dtc245200155"`, `"machine": "6d32d0fe3f5b"`)
  - Ca 4 (`POST :5200/api/submissions`): `202 Accepted` (`"submissionId": 15502`, `"status": "Processing"`)
  - Ca 5 (`GET :5300/api/submissions/15502/notifications`): `200 OK` (`"studentId": "dtc245200155"`, `"score": 10`, `"status": "Graded"`)
  - Ca 6 (`GET :5200/api/submissions/15502`): `200 OK` (`"status": "Processing"` – đúng thiết kế tách biệt Bài 7)
  - Ca 7 (`GET :5200/api/submissions/99999`): `404 Not Found` (`SUBMISSION_NOT_FOUND`)
  - Ca 8 (`POST :5200/api/submissions` JSON hỏng): `400 Bad Request` (`INVALID_JSON`)
  - Ca 9 (`POST :5200/api/submissions` khi dừng RabbitMQ): `500 Internal Server Error` (`4047 ms`), trong khi Ca 1 vẫn `200 Healthy`.

### 4.2. Danh sách 6 ảnh minh chứng bắt buộc (B1 – B6)

#### B1 – OpsDemo chạy 2 tiến trình cục bộ (`:5100` & `:5000`) + Ca 4 `GET /api/status`
![B1 - OpsDemo 2 tiến trình](anh/B1.png)

#### B2 – OpsDemo trong Docker Compose (`2 container healthy`) + Ca 3 `GET /api/config`
![B2 - OpsDemo Docker Compose](anh/B2.png)

#### B3 – Thí nghiệm Retry (`Ca 5–6: fail × 2` → `200`, `elapsedMs: 2685`) + log `WebApi`
![B3 - Retry WebApi](anh/B3.png)

#### B4 – EduSubmitCompose `docker compose up -d` & `docker compose ps` (`edusubmit-dtc245200155-*`, 3 container healthy, đầy đủ `PORTS`)
![B4 - EduSubmitCompose ps](anh/B4.png)

#### B5 – `realtime-client` nhận điểm bài `15501` qua SignalR + RabbitMQ Management UI `Connections` (`rabbit@rmq-dtc245200155`)
![B5 - RealtimeClient và RabbitMQ Connections](anh/B5.png)

#### B6 – `EduSubmitCompose/requests.http` và kết quả Ca 5 (`200 Graded`, `submissionId: 15502`, `"studentId": "dtc245200155"`)
![B6 - requests.http Ca 5](anh/B6.png)

---

## 5. Bảng phá thử bắt buộc (PT1 – PT4)

| Ca | Thao tác | Dự đoán (viết TRƯỚC khi chạy) | Kết quả thấy thực tế | Ảnh minh chứng | Giải thích (vì sao) |
|---|---|---|---|---|---|
| **PT1** | OpsDemo bật lỗi `lose-reply × 1` trên `BackendWorker`; **(a)** gửi `POST /api/jobs` không có `Idempotency-Key` (Ca 12–13); **(b)** bật lại `lose-reply × 1` và gửi `POST /api/jobs` có `Idempotency-Key: dtc245200155-bai-01` (Ca 14–15), sau đó kiểm tra `GET :5100/api/tasks` (Ca 16). | **(a)** Khi không có khóa, `WebApi` tưởng gửi thất bại nên thử lại và tạo thành 2 task trùng cho cùng 1 job. **(b)** Khi có `Idempotency-Key`, dù thử lại vẫn chỉ tạo 1 task duy nhất và trả lại kết quả cũ. | **(a)** `jobId = 15501` bị tạo thành **2 task trùng (`task #1` và `task #2`)** trong `BackendWorker` sau khi `WebApi` thử lại lần 1 (`1308 ms`, HTTP 500). **(b)** `jobId = 15502` với khóa `dtc245200155-bai-01` tạo `task #3`; ở lần thử lại, `BackendWorker` ghi `TRUNG KHOA - tra lai ket qua cu` (`replay: true`). `GET /api/tasks` trả `count: 3` (`#1: 15501`, `#2: 15501`, `#3: 15502`). | ![PT1a](anh/PT1a.png) ![PT1b](anh/PT1b.png) | Đây là lỗi **bỏ sót khi gửi (send-omission)**: Backend đã xử lý xong `task #1` nhưng phản hồi bị mất (giả lập 500). Bộ Resilience ở WebApi **thử lại POST**, nhưng POST vốn không tự **lũy đẳng** nên lần gọi thứ 2 sinh thêm `task #2`. Khi gắn `Idempotency-Key`, Backend lưu ánh xạ **khóa cũ → kết quả cũ**, biến thao tác POST thành **lũy đẳng** nên lần retry không tạo dữ liệu trùng. |
| **PT2** | Trong EduSubmitCompose: chạy `docker compose stop grading-worker`; nộp 1 bài bằng `docker compose run --rm --no-deps realtime-client` và nộp thêm 2 bài bằng `POST :5200/api/submissions` (Ca 4); xem tab Queues trên RabbitMQ (`PT2a`); sau đó `docker compose start grading-worker` và đọc log (`PT2b`). | API vẫn nhận bài và trả 202, nhưng máy khách SignalR sẽ hết thời gian chờ 15 giây; 3 job nằm lại trong hàng đợi chứ không bị mất; khi bật lại `grading-worker`, cả 3 bài sẽ được chấm đủ. | `realtime-client` (bài `15503`) báo `Qua thoi gian cho thong bao SubmissionGraded.` sau 15s; 2 POST tiếp theo (`15504`, `15505`) đều trả `202 Accepted`. Trên RabbitMQ UI, `edusubmit.grading.jobs` hiện **`Ready = 3`, `Unacked = 0`, `Consumers = 0`**. Sau khi `docker compose start grading-worker`, worker chấm đủ 3 bài **đúng thứ tự**: `15503 (score=10)` lúc `02:22:55`, `15504 (score=8)` lúc `02:22:57`, `15505 (score=6)` lúc `02:22:59`. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) | Đây là biểu hiện rõ của **lỗi một phần**: `grading-worker` dừng nhưng `submission-api`, `notification-api` và `rabbitmq` vẫn hoạt động bình thường. Nhờ **hàng đợi durable** (`edusubmit.grading.jobs`) và thông điệp `Persistent`, RabbitMQ tách rời vòng đời API và Worker nên không làm mất bài nộp; khi Worker sống lại, các job được tiêu thụ đúng **thứ tự** FIFO. (Cần cờ `--no-deps` vì nếu không, `compose run` sẽ tự khởi động lại `grading-worker` theo `depends_on`.) |
| **PT3** | Chạy `docker compose stop rabbitmq`; gọi Ca 9 (`POST :5200/api/submissions`) và Ca 1 (`GET :5200/health`), kiểm tra `docker compose ps` (`PT3a`); sau đó chạy `docker compose start rabbitmq`, chờ ~25 giây và chạy lại `docker compose run --rm realtime-client` (`PT3b`). | Khi RabbitMQ dừng, nộp bài sẽ lỗi 500 vì không đẩy được job, nhưng `/health` của API vẫn trả 200; khi bật lại RabbitMQ, các dịch vụ sẽ tự kết nối lại và chấm được bài mới. | Ca 9 trả **`500 Internal Server Error`** sau `4047 ms` (và bài `15506` bị kẹt mãi ở trạng thái `Processing` trên `Submission.Api`), trong khi Ca 1 `GET :5200/health` vẫn trả **`200 Healthy`** và `docker compose ps` báo cả 3 dịch vụ .NET vẫn `Up`. Sau `docker compose start rabbitmq` và chờ ~25s, worker & `Notification.Api` tự kết nối lại; `realtime-client` nộp bài `15507` và nhận `SignalR: submission 15507 da cham xong, score=10`. | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) | RabbitMQ là **phụ thuộc chung** của toàn bộ luồng nộp–chấm–báo điểm: khi broker dừng, cả luồng nghiệp vụ tê liệt dù tiến trình các dịch vụ vẫn `Up`. Endpoint **`/health` nông** chỉ kiểm tra tiến trình HTTP còn sống chứ không kiểm tra kết nối RabbitMQ nên vẫn báo `200 Healthy`. Khi RabbitMQ bật lại, `RabbitMQ.Client 7.2.2` với `AutomaticRecoveryEnabled = true` thực hiện **tự khôi phục kết nối** giúp hệ thống hoạt động lại mà không cần khởi động lại các container .NET. |
| **PT4** | Sửa tạm trong `EduSubmitCompose/compose.yaml` dòng `RabbitMq__HostName: rabbitmq` của `grading-worker` thành `localhost`; chạy `docker compose up -d`, sau đó kiểm tra `docker compose ps -a` và `docker compose logs grading-worker`. (Sau khi chụp ảnh đã khôi phục lại `rabbitmq` và xác minh chạy lại bình thường.) | `grading-worker` sẽ không kết nối được RabbitMQ vì nó gọi vào `127.0.0.1:5672` của chính container mình, ném ngoại lệ chưa xử lý và container thoát (`Exited`). | `docker compose ps -a` cho thấy `edusubmit-dtc245200155-grading-worker-1` ở trạng thái **`Exited (139)`** sau 5 giây. Log ghi rõ: `BrokerUnreachableException` → `ConnectFailureException: Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Sau khi sửa lại `rabbitmq` và `docker compose up -d`, `grading-worker` quay lại `Up` bình thường. | ![PT4](anh/PT4.png) | Mỗi container có network namespace riêng nên **`localhost` trong container** luôn trỏ về chính container đó, không phải máy thật hay container RabbitMQ. Để giao tiếp trong mạng nội bộ Compose (`edusubmit-dtc245200155_default`), bắt buộc dùng **tên service** (`rabbitmq`) để DNS nội bộ phân giải sang IP container broker. Vì lỗi xảy ra ngay lần kết nối đầu tiên trong `Main` và không có `try/catch`, tiến trình dừng đột ngột khiến container rơi vào trạng thái **`Exited`**. |

---

## 6. Trả lời 3 câu hỏi giải thích bắt buộc

### Câu 1: Image và Container khác nhau thế nào? Minh họa bằng kết quả `docker images` và `docker compose ps` thật trên máy em

- **Docker Image** là **bản thiết kế chỉ đọc (immutable template)** chứa mã nguồn đã biên dịch (`.dll`), thư viện phụ thuộc và runtime (`.NET 10 aspnet/runtime`), được xây dựng từ `Dockerfile` (giống như `class` trong lập trình hướng đối tượng). Một image có thể nằm tĩnh trên đĩa và được dùng để tạo ra nhiều container giống hệt nhau.
- **Docker Container** là **thực thể đang chạy (running instance)** được sinh ra từ một image (giống như đối tượng `new` từ `class`), có không gian tiến trình riêng (`PID=1`), địa chỉ IP riêng trong mạng nội bộ Compose, cổng ánh xạ (`PORTS`), biến môi trường riêng và vòng đời (`Up (healthy)`, `Exited (0)`, `Exited (139)`).

**Kết quả thực tế `docker images` trên máy của em (`dtc245200155`):**
```text
REPOSITORY                                TAG              IMAGE ID       SIZE
edusubmit-dtc245200155-realtime-client    latest           6eeabc8009a3   303MB
edusubmit-dtc245200155-submission-api     latest           554a712a781e   342MB
edusubmit-dtc245200155-notification-api   latest           7f7ec50ed9b0   342MB
edusubmit-dtc245200155-analytics-worker   latest           ba964a20e6e7   302MB
edusubmit-dtc245200155-grading-worker     latest           b81b17538841   302MB
opsdemo-dtc245200155-webapi               latest           870ab02e0fd3   343MB
opsdemo-dtc245200155-backendworker        latest           3596ae221021   342MB
mcr.microsoft.com/dotnet/sdk              10.0             20ea3ff66cb4   1.3GB
mcr.microsoft.com/dotnet/aspnet           10.0             482bca7e7729   342MB
mcr.microsoft.com/dotnet/runtime          10.0             5248d1fe87c7   301MB
rabbitmq                                  3-management     e582c0bc7766   392MB
```
*(Nhờ multi-stage Dockerfile, image chạy thật của `submission-api` là `342MB`, `grading-worker` là `302MB` – nhỏ hơn khoảng **4 lần** so với `dotnet/sdk:10.0` `1.3GB`.)*

**Kết quả thực tế `docker compose ps` trong `EduSubmitCompose` trên máy của em:**
```text
NAME                                        IMAGE                                     COMMAND                  SERVICE            CREATED          STATUS                    PORTS
edusubmit-dtc245200155-analytics-worker-1   edusubmit-dtc245200155-analytics-worker   "dotnet Analytics.Wo…"   analytics-worker   19 seconds ago   Up 7 seconds              
edusubmit-dtc245200155-grading-worker-1     edusubmit-dtc245200155-grading-worker     "dotnet Grading.Work…"   grading-worker     19 seconds ago   Up 6 seconds              
edusubmit-dtc245200155-notification-api-1   edusubmit-dtc245200155-notification-api   "dotnet Notification…"   notification-api   19 seconds ago   Up 7 seconds (healthy)    0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200155-rabbitmq-1           rabbitmq:3-management                     "docker-entrypoint.s…"   rabbitmq           19 seconds ago   Up 19 seconds (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc245200155-submission-api-1     edusubmit-dtc245200155-submission-api     "dotnet Submission.A…"   submission-api     19 seconds ago   Up 7 seconds (healthy)    0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```
Từ hai bảng trên thấy rõ: cột `IMAGE` (ví dụ `edusubmit-dtc245200155-submission-api` ID `554a712a781e`, `342MB`) là tệp ảnh tĩnh; còn `edusubmit-dtc245200155-submission-api-1` ở `docker compose ps` là container đang sống (`Up 7 seconds (healthy)`), mở cổng `5200->8080/tcp`, và khởi động chậm hơn `rabbitmq` (`Up 19 seconds (healthy)`) 12 giây nhờ `depends_on: condition: service_healthy`.

---

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`? (Dẫn ảnh PT4)

- Trong Docker, mỗi container có **network namespace và giao diện loopback (`127.0.0.1` / `localhost`) cô lập riêng**. Khi `grading-worker` gọi `localhost:5672`, nó đang cố kết nối vào cổng `5672` của **chính container `edusubmit-dtc245200155-grading-worker-1`**, nơi hoàn toàn không có RabbitMQ chạy.
- Ngược lại, Docker Compose tự tạo mạng bridge nội bộ `edusubmit-dtc245200155_default` kèm **máy chủ DNS nội bộ** ánh xạ tên từng service (`rabbitmq`, `submission-api`, `notification-api`) sang địa chỉ IP thật của container tương ứng (ví dụ `172.21.0.x` thấy trong tab Connections ở [B5.png](anh/B5.png)). Quy ước dấu `__` (hai gạch dưới) của .NET Configuration ánh xạ biến môi trường `RabbitMq__HostName` thành khóa `RabbitMq:HostName` mà không phải sửa code.
- **Minh chứng thực tế tại ảnh [PT4.png](anh/PT4.png):** Khi sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker`, container `edusubmit-dtc245200155-grading-worker-1` lập tức sập sang trạng thái **`Exited (139)`** với lỗi `RabbitMQ.Client.Exceptions.ConnectFailureException: Connection failed, host 127.0.0.1:5672` (`SocketException (111): Connection refused`). Khi đổi lại `RabbitMq__HostName: rabbitmq`, container kết nối thành công và hoạt động ổn định.

---

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào? (Nêu số task và mã job thật trên máy em)

- **Dạng lỗi:** **Lỗi bỏ sót khi gửi (send-omission failure)** kết hợp với việc **tự động thử lại (retry) thao tác POST không lũy đẳng**. Cụ thể ở **PT1a** ([PT1a.png](anh/PT1a.png)), khi em gửi Ca 13 (`POST /api/jobs` không có `Idempotency-Key`), `WebApi` sinh **`jobId = 15501`** và gửi sang `BackendWorker`:
  1. Lần gọi đầu tiên: `BackendWorker` nhận `job=15501` và lưu thành công **`task #1`**, nhưng công tắc `lose-reply` giả lập mất phản hồi và trả về `HTTP 500`.
  2. `WebApi` không biết `task #1` đã được lưu nên `AddStandardResilienceHandler` tự thử lại sau `1308 ms` (`Thu lai lan 1 sau 1308 ms. Ly do: HTTP 500`).
  3. Lần gọi thứ hai: `BackendWorker` nhận lại đúng `job=15501` nhưng không có khóa định danh nên tạo thêm **`task #2`** (trùng lặp). Kết quả là 1 job `15501` bị xử lý thành **2 task (`#1` và `#2`)**.
- **Cách `Idempotency-Key` sửa lỗi:** Ở **PT1b** ([PT1b.png](anh/PT1b.png)), khi em gửi Ca 15 (`POST /api/jobs`) kèm header **`Idempotency-Key: dtc245200155-bai-01`**, `WebApi` sinh **`jobId = 15502`**:
  1. Lần gọi đầu tiên: `BackendWorker` lưu **`task #3`** gắn với khóa `dtc245200155-bai-01` trong `ConcurrentDictionary`, rồi giả lập mất phản hồi (`HTTP 500`).
  2. `WebApi` thử lại lần 1; `BackendWorker` tra cứu thấy khóa `dtc245200155-bai-01` đã tồn tại, ghi log **`TRUNG KHOA - tra lai ket qua cu`** và trả ngay bản ghi **`task #3`** kèm `"replay": true` mà **không tạo thêm task #4**.
  3. Kiểm tra bằng Ca 16 (`GET :5100/api/tasks`): tổng số task đúng bằng **`count: 3`** (`taskNo: 1 → jobId: 15501`, `taskNo: 2 → jobId: 15501`, `taskNo: 3 → jobId: 15502`, `idempotencyKey: "dtc245200155-bai-01"`). Như vậy, **gửi lại có kiểm soát + máy chủ lũy đẳng (`Idempotency-Key`)** giúp đạt ngữ nghĩa xử lý chính xác một lần (*effectively-once*).

---

## 7. Bài tập cộng điểm BT4 – Thêm dịch vụ `Analytics.Worker` không sửa dịch vụ cũ

Thực hiện đầy đủ gợi ý BT4 (Slide 51):
- **Không sửa** `Grading.Worker` và `Notification.Api`.
- Thêm hằng `MessagingNames.AnalyticsGradedQueue = "edusubmit.analytics.submission-graded"` trong `EduSubmit.Contracts/Messages.cs`.
- Tạo mới project `src/Analytics.Worker` lắng nghe sự kiện `submission.graded` trên hàng đợi riêng `edusubmit.analytics.submission-graded`, cộng dồn tổng điểm và in **điểm trung bình (`diem TB`)** sau mỗi bài được chấm.
- Thêm `docker/Analytics.Worker.Dockerfile` (image chạy `mcr.microsoft.com/dotnet/runtime:10.0`, `302MB`) và 1 khối `analytics-worker` (`restart: on-failure`, `depends_on: rabbitmq: service_healthy`) trong `EduSubmitCompose/compose.yaml`.
- **Kết quả kiểm chứng thực tế:**
  - Log `analytics-worker` hiển thị:
    - `submission 15501 score=10 | da cham 1 bai, diem TB 10.00`
    - `submission 15502 score=10 | da cham 2 bai, diem TB 10.00`
    - Sau PT2b (`15503: 10`, `15504: 8`, `15505: 6`): `da cham 5 bai, diem TB 8.80`.
  - Trên RabbitMQ Management UI, tab `Exchanges → edusubmit.submission.events → Bindings` hiển thị đầy đủ **2 hàng đợi** cùng lắng nghe `submission.graded`: `edusubmit.notifications.submission-graded` và `edusubmit.analytics.submission-graded`.

![BT4 - Analytics.Worker và 2 Bindings trên Exchange](anh/BT4.png)
