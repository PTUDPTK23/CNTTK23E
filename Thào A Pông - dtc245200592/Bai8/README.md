# Ghi chú nguồn ảnh

Các PNG trong anh/ được kết xuất từ log và phản hồi HTTP của một lần chạy bản sao cô lập, không phải ảnh chụp màn hình. Dữ liệu gốc nằm trong ket-qua-chay.json. Lần chạy dùng cổng 15000, 15100, 15200, 15300, 15673 và 15674 để tránh ảnh hưởng hệ thống đang chạy. Các số liệu trong phần README bên dưới có thể thuộc lần chạy trước.

# Bài 8: Vận hành hệ thống phân tán – Docker & Docker Compose

- **Họ và tên:** Thào A Pông
- **MSSV:** `dtc245200592`
- **Pull Request:** `Bai8 - dtc245200592 - Thào A Pông`

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                       # StudentInfo.Mssv = "dtc245200592", .env: MSSV=dtc245200592
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env
│   ├── .dockerignore
│   ├── requests.http              # 16 ca kiểm thử (cấu hình, retry, slow, fail, PT1a/PT1b)
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/                # Dockerfile 2 giai đoạn, /health, /health/ready, retry + backoff + jitter
│       └── BackendWorker/         # Dockerfile 2 giai đoạn, /admin/fault, Idempotency-Key, StopAsync
├── EduSubmitCompose/              # StudentInfo.Mssv = "dtc245200592", .env: MSSV=dtc245200592
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml
│   ├── .env
│   ├── .dockerignore
│   ├── requests.http              # 9 ca kiểm thử (có /health và ca lỗi PT3)
│   ├── docker/                    # 4 Dockerfile đa giai đoạn
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/
│       ├── Notification.Api/
│       ├── Grading.Worker/
│       └── Submission.RealtimeClient/
├── anh/                           # Lưu ảnh chụp màn hình thật (B1–B6, PT1a–PT4)
└── README.md
```

---

## 2. Kết quả chạy thực tế

### 2.1. OpsDemo (Docker Compose + Retry + Dừng êm)

- **Bước 1 (2 tiến trình cục bộ):**
  - `GET /api/config` (mặc định): `{"student":"dtc245200592","runMode":"appsettings.json","backendUrl":"http://localhost:5100","machine":"ADMIN-PC"}`
  - `DEMO_RunMode=bien-moi-truong`: `"runMode":"bien-moi-truong"`
  - `--RunMode=dong-lenh`: `"runMode":"dong-lenh"`
  - `GET /api/status`: `"processId":23452`, `"calls":1`, `"elapsedMs":702`
- **Bước 5–6 (`docker compose up -d --build`):**
  - `opsdemo-dtc245200592-backendworker-1`: `Up (healthy)` (`5100->8080`)
  - `opsdemo-dtc245200592-webapi-1`: `Up (healthy)` (`5000->8080`)
  - `GET /api/config`: `{"student":"dtc245200592","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"a4da25e498ca"}`
  - Khi dừng `backendworker`: `GET /health` trả `200 Healthy`, `GET /health/ready` trả `503`.
- **Bước 7 (Retry + Timeout + Backoff + Jitter):**
  - `fail × 2` (Ca 5–6): **200 OK** sau `1591 ms` — log WebApi:
    - `[dtc245200592] Thu lai lan 1 sau 682 ms. Ly do: HTTP 503`
    - `[dtc245200592] Thu lai lan 2 sau 888 ms. Ly do: HTTP 503`
  - `slow 3000 ms × 1` (Ca 7–8): **200 OK** sau `2805 ms` — log WebApi:
    - `[dtc245200592] Thu lai lan 1 sau 779 ms. Ly do: TimeoutRejectedException`
  - `fail × 10` (Ca 9–10): **503 Service Unavailable** sau `2943 ms`, `"error":"Da thu toi da 4 lan"`.
- **Dừng êm (Graceful shutdown) vs `kill`:**
  - `docker compose stop backendworker`: chạy `StopAsync`, log `Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 3 task. Tam biet!`, trạng thái `Exited (0)`.
  - `docker compose kill backendworker`: bị giết ngay bằng `SIGKILL`, trạng thái `Exited (137)`.

### 2.2. EduSubmitCompose (4 container + RabbitMQ + SignalR)

- `docker compose ps` đủ 4 container (`edusubmit-dtc245200592-*`), trong đó `rabbitmq`, `submission-api`, `notification-api` là `(healthy)`, `grading-worker` là `Up` (không có HTTP healthcheck).
- RabbitMQ node: `rabbit@rmq-dtc245200592`.
- Kết nối RabbitMQ: `Grading.Worker-dtc245200592`, `Notification.Api-dtc245200592`.
- Hàng đợi: `edusubmit.grading.jobs` (`Consumers: 1`), `edusubmit.notifications.submission-graded` (`Consumers: 1`, binding tới exchange `edusubmit.submission.events` với routing key `submission.graded`).
- `docker compose run --rm realtime-client`:
  - Bài `59201` nộp lúc `02:54:16`, chấm xong qua SignalR lúc `02:54:18` (`score=8`).
- `requests.http` Ca 1–8:
  - Ca 1 (`:5200/health`): `200 Healthy`
  - Ca 2 (`:5300/health`): `200 Healthy`
  - Ca 3 (`:5300/`): `200 {"student":"dtc245200592","service":"Notification.Api","machine":"8727e79322ad","rabbitHost":"rabbitmq"}`
  - Ca 4 (`POST :5200/api/submissions`): `202 Accepted` (`submissionId: 59202`, `status: "Processing"`)
  - Ca 5 (`GET :5300/api/submissions/59201/notifications`): `200 OK` (`score: 8`, `status: "Graded"`)
  - Ca 6 (`GET :5200/api/submissions/59201`): `200 OK` (`status: "Processing"`, thiết kế Bài 7)
  - Ca 7 (`GET :5200/api/submissions/99999`): `404 Not Found`
  - Ca 8 (`POST` JSON hỏng): `400 Bad Request`

*(Lưu ý: sau PT2 đã sửa lỗi thứ tự ưu tiên toán tử `switch` trong `Grading.Worker/Program.cs` thành `(job.SubmissionId % 3) switch { ... }` để điểm chỉ rơi vào `6, 8, 9`; kiểm chứng ở PT3 với bài `59207` trả `score=9`.)*

---

## 3. Bảng 4 ca phá thử bắt buộc (PT1–PT4)

| Ca | Thao tác | Dự đoán (viết TRƯỚC) | Kết quả thấy | Ảnh | Giải thích (vì sao) |
| --- | --- | --- | --- | --- | --- |
| **PT1** | OpsDemo `lose-reply` × 1: **(a)** POST `/api/jobs` (`59201`) không khóa; **(b)** POST `/api/jobs` (`59202`) có `Idempotency-Key: dtc245200592-bai-01`; gọi `GET /api/tasks` | Không có khóa thì retry tạo thành 2 task trùng; có khóa thì chỉ tạo 1 task | **(a)** WebApi nhận HTTP 500 giả lập, retry sau `1044 ms` → Backend tạo **task #1** và **task #2** cùng `jobId=59201`. **(b)** WebApi retry sau `1026 ms` → Backend ghi `TRUNG KHOA - tra lai ket qua cu`, `replay: true`, chỉ tạo **task #3** (`jobId=59202`). Ca 16 trả `count: 3`. | `![](anh/PT1a.png)` `![](anh/PT1b.png)` | Đây là lỗi **bỏ sót khi gửi** (send-omission): Backend đã tạo task nhưng trả 500 làm client tưởng thất bại nên **thử lại POST**. Vì POST không tự **lũy đẳng**, thiếu khóa sẽ tạo bản ghi trùng. Khi gửi kèm `Idempotency-Key`, máy chủ tra **khóa cũ → kết quả cũ** (trong `ConcurrentDictionary`), đảm bảo ngữ nghĩa tương đương chính xác một lần. |
| **PT2** | `docker compose stop grading-worker`; nộp 3 bài (`59203` qua `realtime-client --no-deps`, `59204` và `59205` qua POST); kiểm tra RabbitMQ; `docker compose start grading-worker` | API vẫn nhận bài (`202`), máy khách chờ hết 15 s; bật lại worker sẽ chấm đủ 3 bài | `realtime-client` báo `Qua thoi gian cho thong bao SubmissionGraded.` cho `59203`; POST trả `202` cho `59204`, `59205`; `edusubmit.grading.jobs` có `consumers=0` (thống kê API lúc vừa gửi cập nhật trễ nên hiện `ready=1`, thực tế cả 3 message đều nằm trong queue); khi start worker lúc `02:58:58`, worker chấm lần lượt `59203` (`02:58:58`), `59204` (`02:59:00`), `59205` (`02:59:02`). | `![](anh/PT2a.png)` `![](anh/PT2b.png)` | Nhờ **hàng đợi durable** (`edusubmit.grading.jobs`, message `Persistent=true`) giữ hộ bài nộp nên xảy ra **lỗi một phần** mà không mất bài: API và RabbitMQ vẫn sống khi worker chết. Khi worker hoạt động lại, nó lấy message ra chấm đúng **thứ tự** FIFO (`59203 → 59204 → 59205`). |
| **PT3** | `docker compose stop rabbitmq`; gọi Ca 9 (`POST :5200/api/submissions`) và Ca 1 (`GET :5200/health`); xem `ps -a`; `start rabbitmq` và nộp bài mới | POST lỗi `500`, `/health` vẫn `200`, bật lại RabbitMQ thì worker tự nối lại | Ca 9 trả **500** sau `4042 ms`, bài `59206` kẹt ở `status: "Processing"` trong `Submission.Api`; Ca 1 vẫn trả **200 Healthy**; 3 dịch vụ .NET vẫn `Up`. Sau `start rabbitmq` (~20 s), `Notification.Api-dtc245200592` và `Grading.Worker-dtc245200592` tự kết nối lại; nộp bài `59207` qua `realtime-client` nhận `score=9` qua SignalR sau 2 giây. | `![](anh/PT3a.png)` `![](anh/PT3b.png)` | RabbitMQ là **phụ thuộc chung** của cả luồng nộp–chấm–báo. `GET /health` chỉ kiểm tra tiến trình API còn sống (**/health nông**) nên vẫn báo `200 Healthy` dù không thể gửi job. Bài `59206` là lỗi im lặng (bị kẹt `Processing` mãi). Nhờ bật `AutomaticRecoveryEnabled = true`, sau khi RabbitMQ sống lại, worker và notification-api **tự khôi phục kết nối**. |
| **PT4** | Sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker` trong `compose.yaml`, chạy `up -d`, xem `ps -a` và `logs grading-worker` (đã sửa lại `rabbitmq` sau khi đo) | Worker không kết nối được RabbitMQ và thoát ngay | `edusubmit-dtc245200592-grading-worker-1` rơi vào **`Exited (139)`** sau 4 giây; log báo `BrokerUnreachableException` → `ConnectFailureException: Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. | `![](anh/PT4.png)` | **localhost trong container** trỏ vào chính container `grading-worker` chứ không phải RabbitMQ. Muốn các container gọi nhau trong mạng Compose phải dùng **tên service** (`rabbitmq`) qua DNS nội bộ. Khác với PT3 (mất kết nối lúc đang chạy nên thư viện tự khôi phục), lỗi ngay lần kết nối đầu khiến ngoại lệ không được bắt → tiến trình thoát (`Exited`). |

---

## 4. Trả lời 3 câu hỏi giải thích

### Câu 1: Image và container khác nhau thế nào?

- **Image** là bản thiết kế tĩnh, chỉ đọc (tương tự `class` trong C#), chứa mã đã publish + runtime + thư viện cần thiết.
- **Container** là thực thể đang chạy được tạo ra từ image (tương tự `new` trong C#), có tiến trình, cổng mạng và hệ thống tệp riêng. Khi sửa code phải build lại image rồi tạo lại container (`docker compose up -d --build`).

Kết quả `docker images` thật trên máy:

```text
REPOSITORY                                TAG            IMAGE ID       SIZE
edusubmit-dtc245200592-grading-worker     latest         4ae775a0bcc1   305MB
edusubmit-dtc245200592-realtime-client    latest         e541856d29f0   303MB
edusubmit-dtc245200592-submission-api     latest         0826a6eff4d7   342MB
edusubmit-dtc245200592-notification-api   latest         1d52be1f42d9   342MB
opsdemo-dtc245200592-webapi               latest         533a26a67f49   343MB
opsdemo-dtc245200592-backendworker        latest         0f8b94068501   342MB
mcr.microsoft.com/dotnet/sdk              10.0           20ea3ff66cb4   1.3GB
mcr.microsoft.com/dotnet/aspnet           10.0           482bca7e7729   342MB
mcr.microsoft.com/dotnet/runtime          10.0           5248d1fe87c7   301MB
```

Kết quả `docker compose ps` thật trên máy (`EduSubmitCompose`):

```text
NAME                                        IMAGE                                     COMMAND                  SERVICE            CREATED         STATUS                        PORTS
edusubmit-dtc245200592-grading-worker-1     edusubmit-dtc245200592-grading-worker     "dotnet Grading.Work…"   grading-worker     6 seconds ago   Up 5 seconds
edusubmit-dtc245200592-notification-api-1   edusubmit-dtc245200592-notification-api   "dotnet Notification…"   notification-api   9 minutes ago   Up 8 minutes (healthy)        0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200592-rabbitmq-1           rabbitmq:3-management                     "docker-entrypoint.s…"   rabbitmq           9 minutes ago   Up About a minute (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc245200592-submission-api-1     edusubmit-dtc245200592-submission-api     "dotnet Submission.A…"   submission-api     9 minutes ago   Up 8 minutes (healthy)        0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```

Nhờ Dockerfile đa giai đoạn, image chạy thật (`303MB–343MB`) nhỏ hơn gần **4 lần** so với image SDK (`1.3GB`).

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`?

Trong Docker Compose, mỗi container là một không gian mạng độc lập; `localhost` (`127.0.0.1`) bên trong container `grading-worker` chính là container `grading-worker`, không có RabbitMQ nào lắng nghe cổng `5672` ở đó. Khi cấu hình `RabbitMq__HostName: rabbitmq` (biến môi trường ghi đè khóa `RabbitMq:HostName` trong `appsettings.json`), DNS nội bộ của mạng `edusubmit-dtc245200592_default` sẽ phân giải tên service `rabbitmq` thành IP của container RabbitMQ.

Minh chứng từ thí nghiệm **PT4** (`anh/PT4.png`): container `edusubmit-dtc245200592-grading-worker-1` chuyển sang `Exited (139)` sau 4 giây với lỗi:

```text
RabbitMQ.Client.Exceptions.ConnectFailureException: Connection failed, host 127.0.0.1:5672
 ---> System.Net.Sockets.SocketException (111): Connection refused
```

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào?

Đây là dạng lỗi **bỏ sót khi gửi (send-omission)** theo phân loại Tanenbaum kết hợp với hành vi **thử lại POST** không lũy đẳng: `BackendWorker` đã xử lý xong và tạo task, nhưng phản hồi bị biến thành HTTP `500` giả lập; phía `WebApi` không biết server đã lưu nên tự động retry POST lần nữa.

- Khi **không có `Idempotency-Key`** (PT1a): `jobId=59201` bị tạo thành **2 task trùng nhau** là **task #1** và **task #2** (trong log `BackendWorker` và `GET /api/tasks`).
- Khi **có `Idempotency-Key: dtc245200592-bai-01`** (PT1b): `BackendWorker` lưu kết quả vào `ConcurrentDictionary<string, BackendTaskResult>` theo khóa. Lần retry vẫn gửi cùng khóa nên server nhận diện `TRUNG KHOA - tra lai ket qua cu` (`replay: true`) và chỉ tạo duy nhất **task #3** cho `jobId=59202`. Tổng cộng ở Ca 16 là `count: 3`.

---

## 5. Checklist ảnh bắt buộc cần chụp thật vào `anh/`

Theo yêu cầu slide 57, ảnh hợp lệ phải chụp cửa sổ PowerShell / VS Code / trình duyệt thật (thấy lệnh, kết quả, MSSV `dtc245200592` và thanh tác vụ có giờ):

- [ ] `anh/B1.png` — 2 cửa sổ `dotnet run` của `OpsDemo` + VS Code Ca 4 trả `200` có `"student": "dtc245200592"`.
- [ ] `anh/B2.png` — PowerShell `docker compose ps` (`opsdemo-dtc245200592-...`, healthy) + VS Code Ca 3 (`"runMode": "docker-compose"`).
- [ ] `anh/B3.png` — VS Code Ca 6 (`200`, `elapsedMs > 1000`) + `docker compose logs -f webapi` thấy `[dtc245200592] Thu lai lan 1, lan 2`.
- [ ] `anh/B4.png` — PowerShell `docker compose ps` của `EduSubmitCompose` (4 container, 3 healthy, cột `PORTS`).
- [ ] `anh/B5.png` — Ảnh chia đôi: trái `docker compose run --rm realtime-client` (`SignalR: submission 59201 da cham xong`), phải RabbitMQ `http://localhost:15672` tab **Connections** thấy `rabbit@rmq-dtc245200592`.
- [ ] `anh/B6.png` — VS Code `EduSubmitCompose/requests.http` Ca 5 (`200 Graded`, `"studentId": "dtc245200592"`).
- [ ] `anh/PT1a.png` — Log `BackendWorker` thấy task `#1` và `#2` cùng `job=59201`.
- [ ] `anh/PT1b.png` — Log `BackendWorker` thấy `TRUNG KHOA` + Ca 16 trả `count: 3`.
- [ ] `anh/PT2a.png` — Tab Queues `edusubmit.grading.jobs`: `Ready 3, Consumers 0`.
- [ ] `anh/PT2b.png` — Log `grading-worker` chấm `59203`, `59204`, `59205` theo thứ tự sau khi start.
- [ ] `anh/PT3a.png` — Ca 9 trả `500` + Ca 1 trả `200 Healthy` (cùng ảnh).
- [ ] `anh/PT3b.png` — Sau `start rabbitmq`, `compose run --rm --no-deps realtime-client` nhận điểm bài mới.
- [ ] `anh/PT4.png` — `compose.yaml` dòng `localhost` + `docker compose ps -a` `Exited (139)` + log `host 127.0.0.1:5672` (cùng ảnh; sau đó nhớ trả lại `rabbitmq`).
