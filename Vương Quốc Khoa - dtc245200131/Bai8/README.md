# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

## Thông tin sinh viên

- **Họ và tên:** Vương Quốc Khoa
- **Mã sinh viên (MSSV):** `dtc245200131`
- **Mã job / bài nộp khởi đầu (`IdBase`):** `13100` → bắt đầu từ `13101`, `13102`, ...
- **Tiền tố container Docker Compose:** `opsdemo-dtc245200131-*` và `edusubmit-dtc245200131-*`
- **Node RabbitMQ:** `rabbit@rmq-dtc245200131`
- **Môi trường kiểm thử:** `.NET 10.0.403`, `Docker Desktop 29.10.2`, `RabbitMQ 3.13.7 (rabbitmq:3-management)`

---

## Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                              # Phần 2: 2 dịch vụ nhỏ & 8 kỹ thuật vận hành
│   ├── OpsDemo.slnx
│   ├── compose.yaml                      # name: opsdemo-${MSSV}
│   ├── .env                              # MSSV=dtc245200131
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                     # 18 ca kiểm thử (health, config, retry, timeout, PT1, JSON lỗi)
│   └── src/
│       ├── Shared/StudentInfo.cs         # Mssv = "dtc245200131", IdBase = 13100
│       ├── WebApi/                       # :5000 -> :8080, AddStandardResilienceHandler, /health, /health/ready
│       └── BackendWorker/                # :5100 -> :8080, /admin/fault, Idempotency-Key, SIGTERM graceful stop
├── EduSubmitCompose/                     # Phần 3 + BT4 (cộng điểm): EduSubmit đóng gói hoàn toàn bằng Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml                      # name: edusubmit-${MSSV} (rabbitmq + 4 dịch vụ + profile client)
│   ├── .env                              # MSSV=dtc245200131
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                     # 9 ca kiểm thử (health, machine, 202, Graded, Processing, 404, 400, PT3)
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Analytics.Worker.Dockerfile   # BT4 (cộng điểm)
│   │   └── Submission.RealtimeClient.Dockerfile
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/               # Đã bổ sung --health, AddHealthChecks, MapHealthChecks("/health")
│       ├── Notification.Api/             # Đã bổ sung --health, /health, trường machine = Environment.MachineName
│       ├── Grading.Worker/               # Giữ nguyên (không sửa khi thêm BT4 Analytics.Worker)
│       ├── Analytics.Worker/             # BT4: đếm submission.received + submission.graded
│       └── Submission.RealtimeClient/    # Chạy on-demand qua profile ["client"]
├── anh/                                  # 17 ảnh chụp thật tách riêng (≤ 1 MB/ảnh)
└── README.md
```

---

## Phần 1 – Trả lời 3 câu hỏi giải thích (dẫn số liệu & mã thật trên máy)

### Câu 1: Image và container khác nhau thế nào? Minh họa bằng `docker images` và `docker compose ps`

- **Image** là gói đóng gói **tĩnh, chỉ đọc (read-only)** chứa mã nguồn đã biên dịch (`dotnet publish`), runtime `.NET` và cấu hình khởi chạy (`ENTRYPOINT`, `HEALTHCHECK`), được xây dựng theo hướng dẫn trong `Dockerfile`. Image giống như **lớp (`class`)** trong C#: một image có thể tạo ra nhiều thực thể chạy độc lập, nhưng bản thân image không tự chạy và không giữ trạng thái runtime.
- **Container** là **một tiến trình đang chạy (hoặc đã thoát)** được tạo ra từ một image, có tên máy (hostname) riêng (như `e087269b110e`, `f6dadb9aef7a`, `19caa6fc4b2c`), địa chỉ IP nội bộ riêng trong mạng Compose, tiến trình `PID=1` và trạng thái sống (`Up (healthy)` / `Exited (0)` / `Exited (137)`). Container giống như **đối tượng (`new`)** khởi tạo từ lớp. Khi sửa mã nguồn, phải build lại **image** (`--build`) rồi tạo lại **container**.
- Nhờ **multi-stage Dockerfile** (giai đoạn 1 dùng `mcr.microsoft.com/dotnet/sdk:10.0` dung lượng `1.3GB` để build, giai đoạn 2 chỉ chép bản publish sang `aspnet:10.0` hoặc `runtime:10.0`), các image sản phẩm gọn hơn rất nhiều (~`302MB–343MB`, tiết kiệm ~1 GB mỗi image so với SDK).

**Minh họa thực tế bằng `docker images` trên máy em:**

```text
REPOSITORY                         TAG       SIZE
opsdemo-dtc245200131-webapi        latest    343MB
opsdemo-dtc245200131-backendworker latest    342MB
edusubmit/submission-api           bai8      342MB
edusubmit/notification-api         bai8      342MB
edusubmit/realtime-client          bai8      303MB
edusubmit/grading-worker           bai8      302MB
edusubmit/analytics-worker         bai8      302MB
mcr.microsoft.com/dotnet/sdk       10.0      1.3GB
mcr.microsoft.com/dotnet/aspnet    10.0      342MB
mcr.microsoft.com/dotnet/runtime   10.0      301MB
```

**Minh họa thực tế bằng `docker compose ps` (các container sinh từ các image trên):**

*OpsDemo:*
```text
NAME                                   STATUS                    PORTS
opsdemo-dtc245200131-backendworker-1   Up 15 seconds (healthy)   0.0.0.0:5100->8080/tcp, [::]:5100->8080/tcp
opsdemo-dtc245200131-webapi-1          Up 10 seconds (healthy)   0.0.0.0:5000->8080/tcp, [::]:5000->8080/tcp
```

*EduSubmitCompose:*
```text
NAME                                        STATUS                    PORTS
edusubmit-dtc245200131-analytics-worker-1   Up 20 seconds
edusubmit-dtc245200131-grading-worker-1     Up 20 seconds
edusubmit-dtc245200131-notification-api-1   Up 20 seconds (healthy)   0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200131-rabbitmq-1           Up 38 seconds (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc245200131-submission-api-1     Up 20 seconds (healthy)   0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```

*(Ngoài ra, trong bước O11 với `OpsDemo`, `docker stats --no-stream` cho thấy hai container chỉ dùng `36.97MiB` cho `webapi-1` và `15.37MiB` cho `backendworker-1`; `docker compose stop backendworker` gửi `SIGTERM` giúp `StopAsync` ghi log `Worker dang dung (SIGTERM)... xu ly not 1 task, da xu ly 3 task. Tam biet!` và thoát với mã `Exited (0)`, còn `docker compose kill backendworker` gửi `SIGKILL` khiến container chết ngay với mã `Exited (137)`.)*

---

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`? (Dẫn ảnh PT4)

- Mỗi container trong Docker Compose có **network namespace (giao diện mạng loopback `127.0.0.1` / `localhost`) cô lập hoàn toàn**. Bên trong container `edusubmit-dtc245200131-grading-worker-1`, địa chỉ `localhost` (`127.0.0.1`) trỏ về **chính container `grading-worker`**, nơi không hề có tiến trình RabbitMQ nào đang lắng nghe cổng `5672`.
- Ở **Bài 7**, việc dùng `localhost` vẫn chạy được vì các dịch vụ `.NET` chạy trực tiếp trên máy thật (Windows host), còn container RabbitMQ đã ánh xạ cổng `-p 5672:5672` ra máy thật nên `localhost:5672` của máy thật dẫn tới RabbitMQ.
- Trong **Docker Compose**, các container thuộc cùng một mạng nội bộ (`edusubmit-dtc245200131_default`) có bộ phân giải DNS nội bộ tự động ánh xạ **tên service** (`rabbitmq`, `submission-api`, `notification-api`) sang địa chỉ IP nội bộ của container tương ứng. Dấu hai gạch dưới `__` trong biến môi trường `RabbitMq__HostName: rabbitmq` tương ứng với khóa phân cấp `RabbitMq:HostName` trong cấu hình .NET (và `Grading.Worker` đọc chính xác biến môi trường phân biệt hoa thường `RabbitMq__HostName`).
- **Dẫn chứng từ ảnh [PT4.png](anh/PT4.png):** Khi sửa tạm `RabbitMq__HostName: localhost` trong khối `grading-worker` rồi chạy `docker compose up -d`, container `edusubmit-dtc245200131-grading-worker-1` lập tức thoát với trạng thái **`Exited (139)`** và in lỗi kết nối tới `127.0.0.1:5672`:
  - `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable`
  - `RabbitMQ.Client.Exceptions.ConnectFailureException: Connection failed, host 127.0.0.1:5672`
  - `System.Net.Sockets.SocketException (111): Connection refused`
- Ngay khi khôi phục lại `RabbitMq__HostName: rabbitmq` và chạy `docker compose up -d`, `edusubmit-dtc245200131-grading-worker-1` kết nối thành công và trở lại trạng thái `Up`.

---

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào? (Số liệu thật trên máy)

- **Dạng lỗi:** Đây là lỗi **mất phản hồi / xử lý xong nhưng không rõ kết quả (uncertain outcome / lost reply)** kết hợp với **thử lại trên thao tác không lũy đẳng (`POST`)** — một dạng lỗi kinh điển trong 5 dạng lỗi phân tán (client không phân biệt được server chết *trước* khi xử lý hay chết/mất gói *sau* khi đã xử lý xong).
- **Diễn biến thật ở `PT1a` (không có `Idempotency-Key`, xem [PT1a.png](anh/PT1a.png)):**
  1. Bật công tắc `lose-reply` × 1 (Ca 12), rồi gửi Ca 13 `POST /api/jobs` không có header `Idempotency-Key`.
  2. `WebApi` cấp **`jobId = 13101`** và gửi `POST /api/tasks` sang `BackendWorker`.
  3. Lần 1, `BackendWorker` **đã tạo và lưu `taskNo = 1`** cho `jobId = 13101`, sau đó giả lập mất phản hồi bằng HTTP `500`.
  4. Bộ chịu lỗi `AddStandardResilienceHandler` của `WebApi` thấy HTTP `500` nên tự động thử lại (`[dtc245200131] Thu lai lan 1 sau 854 ms. Ly do: HTTP 500`).
  5. Lần 2, vì không có khóa nhận diện, `BackendWorker` tưởng đây là yêu cầu mới và **tạo thêm `taskNo = 2`** cho cùng `jobId = 13101` rồi trả `HTTP 201 Created` (`elapsedMs = 877`, `replay = false`).
  6. Kết quả Ca 16 (`GET /api/tasks`): **`count = 2`**, gồm **2 task trùng nhau (`taskNo = 1` và `taskNo = 2`) đều có `jobId = 13101`** (`"Nop bai khong co khoa"`).
- **Cách `Idempotency-Key` khắc phục ở `PT1b` (có header `Idempotency-Key: dtc245200131-bai-01`, xem [PT1b.png](anh/PT1b.png)):**
  1. Bật lại `lose-reply` × 1 (Ca 14), rồi gửi Ca 15 `POST /api/jobs` kèm header **`Idempotency-Key: dtc245200131-bai-01`**. `WebApi` cấp **`jobId = 13102`** và chuyển tiếp nguyên header đó sang `BackendWorker`.
  2. Lần 1, `BackendWorker` lưu kết quả **`taskNo = 3`** gắn với khóa `dtc245200131-bai-01` vào `ConcurrentDictionary` rồi trả `500` (`Da xu ly task #3 nhung GIA LAP MAT PHAN HOI (tra 500)`).
  3. `WebApi` tự thử lại lần 1 kèm đúng `Idempotency-Key: dtc245200131-bai-01`.
  4. Lần 2, `BackendWorker` tra khóa trong bảng đã lưu, phát hiện trùng khóa (`TRUNG KHOA - tra lai ket qua cu`), **không tạo task mới** mà trả lại ngay kết quả cũ của **`taskNo = 3`** với `HTTP 200 OK` và **`replay = true`** (`elapsedMs = 1321`).
  5. Kết quả Ca 16 (`GET /api/tasks`): **`count = 3`** (chỉ tăng đúng 1 task từ 2 lên 3); **`jobId = 13102` chỉ có duy nhất 1 task là `taskNo = 3`**.
- **Kết luận:** Thao tác `POST` kết hợp **retry có giới hạn** chỉ an toàn (đạt ngữ nghĩa gần chính xác một lần) khi máy chủ đảm bảo tính **lũy đẳng (idempotency)** thông qua `Idempotency-Key`: gọi lại nhiều lần với cùng khóa chỉ tạo tác động đúng 1 lần.

---

## Phần 2 – Bảng phá thử (PT1–PT4)

| Ca | Thao tác | Dự đoán (ghi trước khi chạy) | Kết quả thật trên máy (`dtc245200131`) | Ảnh minh chứng | Giải thích |
|---|---|---|---|---|---|
| **PT1** | OpsDemo: Bật `lose-reply` × 1, gửi `POST /api/jobs` không có `Idempotency-Key` (Ca 12–13, 16); bật lại `lose-reply` × 1, gửi có `Idempotency-Key: dtc245200131-bai-01` (Ca 14–16) | **PT1a:** WebApi nhận HTTP 500 sẽ tự retry nên Backend tạo 2 task cho cùng 1 job.<br>**PT1b:** Nhờ có `Idempotency-Key`, lần retry sẽ khớp khóa cũ, không tạo thêm task mới và trả `replay: true`. | **PT1a:** Ca 13 trả `HTTP 201` (`elapsedMs=877`, `jobId=13101`, `taskNo=2`, `replay=false`). Log `webapi-1` ghi `Thu lai lan 1 sau 854 ms. Ly do: HTTP 500`. Ca 16 có `count=2`: **task `#1` và `#2` đều mang `jobId=13101`**.<br>**PT1b:** Ca 15 trả `HTTP 200` (`elapsedMs=1321`, `jobId=13102`, `taskNo=3`, `replay=true`). Log `backendworker-1` ghi `TRUNG KHOA - tra lai ket qua cu`. Ca 16 có `count=3`: **`jobId=13102` chỉ có đúng 1 task `#3`**. | ![PT1a](anh/PT1a.png)<br>![PT1b](anh/PT1b.png) | Đúng với dự đoán. `lose-reply` mô phỏng lỗi **mất phản hồi sau khi xử lý xong**; `StandardResilienceHandler` tự thử lại cả `POST`. Nếu không có `Idempotency-Key`, retry gây trùng lặp dữ liệu (2 task cho 1 job). Khi gắn `Idempotency-Key`, server trở nên **lũy đẳng**: lần gọi lại chỉ phát lại kết quả đã lưu (`task #3`, `replay=true`). |
| **PT2** | EduSubmit: `docker compose stop grading-worker` → `docker compose run --rm --no-deps realtime-client` → gửi Ca 4 thêm 2 lần → mở RabbitMQ tab Queues → `docker compose start grading-worker` | `Submission.Api`, `Notification.Api`, `RabbitMQ` vẫn chạy nên vẫn nhận bài (`202`), nhưng `realtime-client` sẽ quá giờ 15s vì không ai chấm. 3 bài nộp nằm chờ trong hàng đợi bền `edusubmit.grading.jobs` (`Ready=3`). Bật lại worker sẽ chấm đủ cả 3 bài theo thứ tự FIFO. | `realtime-client` nộp **`13103`** (`02:19:32`) và quá giờ 15s (`Qua thoi gian cho thong bao SubmissionGraded.`). 2 lần Ca 4 tạo **`13104`** và **`13105`** đều trả `HTTP 202 Processing`. RabbitMQ tab Queues hiện `edusubmit.grading.jobs` có `Features: D`, **`Ready = 3`, `Unacked = 0`, `Total = 3`**. Sau `docker compose start grading-worker`, log chấm lần lượt đúng thứ tự: **`13103`** (`score=8`, `02:20:05`), **`13104`** (`score=6`, `02:20:07`), **`13105`** (`score=6`, `02:20:09`). | ![PT2a_terminal](anh/PT2a_terminal.png)<br>![PT2a_queues](anh/PT2a_queues.png)<br>![PT2b](anh/PT2b.png) | Đúng với dự đoán. Đây là **lỗi một phần (partial failure)**: chỉ worker chấm bài dừng, các thành phần nhận bài và thông báo vẫn hoạt động bình thường. Dùng `--no-deps` để Compose không tự bật lại `grading-worker`. Nhờ **hàng đợi bền (`durable=true`) + message persistent**, không có bài nào bị mất; khi worker lên lại, RabbitMQ giao đủ 3 bài theo đúng thứ tự FIFO. |
| **PT3** | EduSubmit: `docker compose stop rabbitmq` → gửi Ca 9 + Ca 1 + `docker compose ps -a` → `docker compose start rabbitmq`, chờ ~28s → nộp bài mới bằng `realtime-client` + kiểm tra Ca 6 cho bài nộp lúc RabbitMQ tắt | RabbitMQ là phụ thuộc chung nên Ca 9 sẽ lỗi `500` vì không kết nối được broker, nhưng Ca 1 (`GET /health`) vẫn trả `200 Healthy` (chỉ kiểm tra tiến trình). Sau khi bật lại RabbitMQ, các dịch vụ tự kết nối lại nên nộp bài mới thành công; riêng bài nộp thất bại lúc RabbitMQ tắt có thể bị kẹt ở trạng thái `Processing`. | `edusubmit-dtc245200131-rabbitmq-1` ở trạng thái `Exited (0)`. Ca 9 trả **`HTTP 500 InternalServerError`**, nhưng Ca 1 vẫn trả **`HTTP 200: Healthy`** và `submission-api-1`, `notification-api-1` vẫn báo `(healthy)`. Sau `docker compose start rabbitmq` và chờ 28s (`rabbitmq-1 Up 28 seconds (healthy)`), `realtime-client` nộp bài mới **`13107`** (`02:20:58`) và nhận điểm **`score=8`** qua SignalR (`02:21:00`). Kiểm tra Ca 6 cho bài **`13106`** (nộp lúc RabbitMQ tắt) vẫn trả `{"submissionId":13106,"status":"Processing"}`. | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) | Đúng với dự đoán. RabbitMQ là **phụ thuộc chung (shared dependency)**: khi nó tắt, luồng gửi job gãy toàn bộ (`500`). `/health` chỉ là **liveness probe** (hỏi tiến trình còn sống hay không, không kiểm tra kết nối RabbitMQ) nên vẫn báo `Healthy` (khác với `/health/ready`). Khi RabbitMQ chạy lại, `RabbitMQ.Client` tự phục hồi kết nối (`AutomaticRecoveryEnabled`) nên bài mới `13107` thông suốt. Bài `13106` bị kẹt `Processing` vì `SubmissionStore` đã tạo trạng thái trước khi `PublishAsync` ném lỗi. |
| **PT4** | EduSubmit: Sửa tạm `RabbitMq__HostName: localhost` ở khối `grading-worker` trong `compose.yaml` → `docker compose up -d` → `docker compose ps -a` & `docker compose logs grading-worker` → khôi phục lại `rabbitmq` | Trong container, `localhost` là chính `grading-worker` chứ không phải `rabbitmq`, nên worker sẽ không kết nối được tới `127.0.0.1:5672`, ném `BrokerUnreachableException` (`Connection refused`) và thoát container. | `edusubmit-dtc245200131-grading-worker-1` thoát ngay với **`Exited (139)`**; log in `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable`, `ConnectFailureException: Connection failed, host 127.0.0.1:5672`, `SocketException (111): Connection refused`. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, `grading-worker-1` trở lại trạng thái `Up`. | ![PT4](anh/PT4.png) | Đúng với dự đoán. Mỗi container có loopback `localhost` (`127.0.0.1`) riêng biệt; trong Bài 7 chạy trực tiếp trên host nên `localhost:5672` trỏ đúng vào cổng publish của RabbitMQ, còn trong Compose container phải gọi nhau qua **tên service** (`rabbitmq`) trên mạng nội bộ Compose. Đã khôi phục `compose.yaml` về `RabbitMq__HostName: rabbitmq`. |

---

## Phần 3 – Ảnh chạy đúng (B1–B6) và Bài tập cộng điểm BT4 (B7)

| Ảnh | Mô tả & Kết quả xác nhận | Hình ảnh |
|---|---|---|
| **B1** | `OpsDemo` chạy cục bộ 2 tiến trình (`BackendWorker :5100` `PID=13064` + `WebApi :5000`), Ca 4 `GET /api/status` trả `HTTP 200 OK` (`elapsedMs=251`, `student="dtc245200131"`), Ca 3 `runMode="appsettings.json"`. *(Bước O4 cũng đã kiểm thử phân lớp: `DEMO_RunMode="bien-moi-truong"` thắng `appsettings.json`, `--RunMode=dong-lenh` thắng biến môi trường.)* | ![B1](anh/B1.png) |
| **B2** | `OpsDemo` chạy trong Docker Compose: `opsdemo-dtc245200131-backendworker-1` và `opsdemo-dtc245200131-webapi-1` đều `Up (healthy)`, Ca 1–2 `200 Healthy`, Ca 3 `runMode="docker-compose"`, `backendUrl="http://backendworker:8080"`, `machine="e087269b110e"`. | ![B2](anh/B2.png) |
| **B3** | `OpsDemo` Retry & Timeout: Ca 5 bật `fail × 2`, Ca 6 `GET /api/status` vẫn trả `HTTP 200 OK` sau `2644 ms`; log `webapi-1` có `Thu lai lan 1 sau 719 ms. Ly do: HTTP 503` và `Thu lai lan 2 sau 1893 ms. Ly do: HTTP 503`. *(Đã kiểm thử thêm Ca 7–8 `slow 3000ms` → `200` sau `3185 ms`, Ca 9–10 `fail × 10` → `503` sau 4 lần `3707 ms`, Ca 17 JSON hỏng → `400`.)* | ![B3](anh/B3.png) |
| **B4** | `EduSubmitCompose` chạy toàn hệ thống bằng `docker compose up -d`: 5 container `edusubmit-dtc245200131-*` đều `Up`, trong đó 3 container có healthcheck (`rabbitmq-1`, `submission-api-1`, `notification-api-1`) đều `(healthy)`, mở đúng cổng `5200`, `5300`, `5672`, `15672`, kèm dung lượng 5 image `edusubmit/*:bai8` (`302MB–342MB`). | ![B4](anh/B4.png) |
| **B5a** | Máy khách trong container (`docker compose run --rm realtime-client`): kết nối SignalR tới `http://notification-api:8080/hubs/submissions`, nộp `submission 13101` (`02:19:02`) và nhận điểm `score=8` (`02:19:04`). | ![B5a](anh/B5a.png) |
| **B5b** | RabbitMQ Management tab **Connections** (tách riêng ảnh): thấy node `rabbit@rmq-dtc245200131` và tên kết nối mang MSSV (`Grading.Worker-dtc245200131`, `Analytics.Worker-dtc245200131`, `Notification.Api-dtc245200131`). | ![B5b](anh/B5b.png) |
| **B6** | Kiểm thử `EduSubmitCompose/requests.http` Ca 1–8: Ca 1–2 `200 Healthy`, Ca 3 `machine="19caa6fc4b2c"`, Ca 4 `202 Processing` (`submissionId=13102`), Ca 5 `200 OK` (`studentId="dtc245200131"`, `score=8`, `status="Graded"`), Ca 6 `200 Processing`, Ca 7 `404`, Ca 8 `400`. | ![B6](anh/B6.png) |

---

## Phần 4 – Bài tập cộng điểm: BT4 (Thêm dịch vụ `Analytics.Worker` vào Docker Compose)

- **Cách làm:** Sao chép khuôn `docker/Grading.Worker.Dockerfile` thành `docker/Analytics.Worker.Dockerfile` (dùng runtime `mcr.microsoft.com/dotnet/runtime:10.0`, image `edusubmit/analytics-worker:bai8` chỉ `302MB`) và thêm một khối service `analytics-worker` vào `EduSubmitCompose/compose.yaml` (`RabbitMq__HostName: rabbitmq`, `depends_on: rabbitmq: service_healthy`).
- **Tính tách rời (loose coupling):** **Không sửa bất kỳ dòng mã nào của `Grading.Worker` hay `Notification.Api`.** Khi `analytics-worker` khởi động, nó tự tạo hàng đợi bền `edusubmit.analytics.submission-events` và bind vào topic exchange `edusubmit.submission.events` với hai routing key `submission.received` và `submission.graded`.
- **Minh chứng thực tế:**
  - **Ảnh [B7a.png](anh/B7a.png):** Log `docker compose logs analytics-worker` ghi nhận đầy đủ sự kiện của cả 2 bài nộp `13101` và `13102` (`[dtc245200131] Thong ke: da nhan 2 bai, da cham 2 bai`).
  - **Ảnh [B7b.png](anh/B7b.png):** Trang quản trị RabbitMQ mục **Exchanges → `edusubmit.submission.events` → Bindings** hiển thị đồng thời cả hai hàng đợi (`edusubmit.analytics.submission-events` và `edusubmit.notifications.submission-graded`) trên node `rabbit@rmq-dtc245200131`.

| Ảnh BT4 | Mô tả | Hình ảnh |
|---|---|---|
| **B7a** | Log `analytics-worker` đếm sự kiện `submission.received` & `submission.graded` trong Compose | ![B7a](anh/B7a.png) |
| **B7b** | RabbitMQ UI `Exchanges → edusubmit.submission.events → Bindings` có thêm hàng đợi `edusubmit.analytics.submission-events` | ![B7b](anh/B7b.png) |

---

## Hướng dẫn chạy lại

### 1. Chạy `OpsDemo`
```powershell
cd OpsDemo
docker compose up -d --build
docker compose ps
# Gửi các ca kiểm thử trong OpsDemo/requests.http
docker compose down
```

### 2. Chạy `EduSubmitCompose`
```powershell
cd EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
# Gửi các ca kiểm thử trong EduSubmitCompose/requests.http
# Mở trang quản trị RabbitMQ: http://localhost:15672 (guest / guest)
docker compose down
```
