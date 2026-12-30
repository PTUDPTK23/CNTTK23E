# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi (PI 8.2 – 8.3)

## Thông tin sinh viên
- **Họ tên:** Đường Thị Tiến
- **MSSV:** `dtc245200850`
- **Dãy mã job / bài nộp:** `85001`, `85002`, ... (`0850 × 100 + 1`)
- **RabbitMQ Node:** `rabbit@rmq-dtc245200850`

## Cấu trúc thư mục
```text
Bai8/
├── OpsDemo/                  # Phần 2: WebApi + BackendWorker, cấu hình phân lớp, health check, retry, Idempotency-Key
├── EduSubmitCompose/         # Phần 3: EduSubmit (Bài 7) đóng gói 4 Dockerfile + compose.yaml
├── anh/                      # B1..B6, PT1a, PT1b, PT2a, PT2b, PT3a, PT3b, PT4
└── README.md                 # Báo cáo minh chứng B1–B6 và phá thử PT1–PT4
```

---

## 1. Minh chứng chạy được (B1 – B6)

### B1 – OpsDemo chạy tay 2 tiến trình (`dotnet run`)
Hai tiến trình `BackendWorker` (cổng `5100`) và `WebApi` (cổng `5000`) chạy trên cùng máy thật (`LAPTOP-8FEBQG5B`). Gửi Ca 4 (`GET http://localhost:5000/api/status`) nhận `HTTP 200 OK` với `"student":"dtc245200850"`, `"webapi":"LAPTOP-8FEBQG5B"`, `"backend":"LAPTOP-8FEBQG5B"`.
![B1](anh/B1.png)

### B2 – OpsDemo chạy bằng Docker Compose (`2 container (healthy)`)
Chạy `docker compose up -d --build`: `backendworker-1` khởi động và đạt `(healthy)` trước rồi `webapi-1` mới khởi động (`depends_on: condition: service_healthy`). Cả 2 container mang MSSV `opsdemo-dtc245200850-backendworker-1` và `opsdemo-dtc245200850-webapi-1` đều `(healthy)`. Ca 3 (`GET /api/config`) trả `"runMode":"docker-compose"` và `"backendUrl":"http://backendworker:8080"` (biến môi trường ghi đè `appsettings.json`), `webapi` và `backend` có 2 mã container khác nhau (`1d9e3e4cefed` và `2b04a9e48fb4`).
![B2](anh/B2.png)

### B3 – Timeout và Retry (`StandardResilienceHandler`)
Bật lỗi `fail` 2 lần (Ca 5) rồi gọi `GET /api/status` (Ca 6): người dùng vẫn nhận `HTTP 200 OK` với `"elapsedMs":1470` (thay vì lỗi `503` như khi chưa có retry). Log `webapi-1` ghi nhận:
- `[dtc245200850] Thu lai lan 1 sau 1366 ms. Ly do: HTTP 503`
- `[dtc245200850] Thu lai lan 2 sau 97 ms. Ly do: HTTP 503`
- `[dtc245200850] /api/status OK sau 1470 ms`
![B3](anh/B3.png)

### B4 – EduSubmitCompose: 4 container Up, 3 (healthy)
Chạy `docker compose --profile client build` và `docker compose up -d`: `rabbitmq-1` đạt `(healthy)` (kiểm tra `check_port_connectivity`), sau đó `submission-api-1` (`5200->8080`), `notification-api-1` (`5300->8080`) đạt `(healthy)` và `grading-worker-1` ở trạng thái `Up`.
![B4](anh/B4.png)

### B5 – Máy khách `realtime-client` trong container + RabbitMQ Connections
Chạy `docker compose run --rm realtime-client` (truyền địa chỉ qua tên service `http://submission-api:8080` và `http://notification-api:8080`): kết nối SignalR, nộp `submission 85002`, nhận điểm `score=8` sau 2 giây. Trên RabbitMQ Management tab `Connections` thấy `Notification.Api-dtc245200850` và `Grading.Worker-dtc245200850` (`running`).
![B5](anh/B5.png)

### B6 – Kiểm thử `requests.http` cho EduSubmitCompose
- Ca 1 (`GET :5200/health`), Ca 2 (`GET :5300/health`): `200 Healthy`.
- Ca 3 (`GET :5300/`): `200 OK` với `"student":"dtc245200850"` và `"machine"` là mã container.
- Ca 4 (`POST /api/submissions`): `202 Accepted` (`submissionId: 85003`, `status: "Processing"`).
- Ca 5 (`GET :5300/api/submissions/85003/notifications`): `200 OK` (`"status":"Graded"`, `"score":8`, `"studentId":"dtc245200850"`).
- Ca 6 (`GET :5200/api/submissions/85003`): `200 OK` (`"status":"Processing"` – đúng thiết kế Bài 7).
- Ca 7 (`99999`): `404 Not Found`; Ca 8 (JSON hỏng): `400 Bad Request`.
![B6](anh/B6.png)

---

## 2. Phá thử PT1 – PT4

| Ca | Thao tác | Dự đoán | Kết quả thật (số liệu thực tế) | Giải thích |
| :--- | :--- | :--- | :--- | :--- |
| **PT1a** | OpsDemo: Bật `lose-reply` 1 lần (Ca 12), gửi `POST /api/jobs` **không có** `Idempotency-Key` (Ca 13), xem `GET /api/tasks` (Ca 16). | `BackendWorker` sẽ xử lý job ở lần gọi đầu tiên nhưng trả `500`. `WebApi` thấy `500` nên tự động retry (vì `StandardResilienceHandler` retry cả `POST`). Backend không có khóa để nhận diện nên sẽ tạo **2 task trùng nhau** cho cùng 1 `jobId`. | Ca 13 trả `201 Created` sau `1287 ms` (`"jobId":85002`, `"taskNo":3`, `"replay":false`). Log `webapi-1` ghi `Thu lai lan 1 sau 1274 ms. Ly do: HTTP 500`. Ca 16 (`GET /api/tasks`) thấy **2 task** cùng `jobId: 85002`: `taskNo: 2` và `taskNo: 3` (`count` tăng từ 1 lên 3). | Đây là lỗi **bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi: Backend đã xử lý xong nhưng phản hồi bị mất (trả 500). `WebApi` nhận `500` nên **retry** `POST /api/tasks`. Vì không có `Idempotency-Key`, Backend coi lần thử lại là yêu cầu mới hoàn toàn nên thực hiện 2 lần (tạo 2 task trùng cho `jobId 85002`). |
| **PT1b** | Bật `lose-reply` 1 lần (Ca 14), gửi `POST /api/jobs` **có** `Idempotency-Key: dtc245200850-bai-01` (Ca 15), xem `GET /api/tasks` (Ca 16). | `WebApi` vẫn nhận `500` ở lần đầu và retry `POST` kèm header `Idempotency-Key`. Lần thử lại, Backend nhận ra khóa đã tồn tại trong `TaskStore._byKey`, không tạo task mới mà trả về kết quả cũ với `replay: true`. | Ca 15 trả `200 OK` sau `1330 ms` (`"jobId":85003`, `"taskNo":4`, `"replay":true`). Log `webapi-1` ghi `Thu lai lan 1 sau 1323 ms. Ly do: HTTP 500`. Ca 16 chỉ thấy **1 task duy nhất** cho `jobId: 85003` (`taskNo: 4`), tổng `count` là 4. | Khi gửi kèm `Idempotency-Key`, lần retry gửi lại đúng khóa cũ giúp Backend áp dụng **tính lũy đẳng (idempotency)**: tra cứu kết quả đã lưu của `taskNo: 4` và trả lại (`200 OK`, `replay: true`), không tạo thêm task trùng dù yêu cầu được gửi 2 lần. |
| **PT2** | EduSubmit: `docker compose stop grading-worker`, chạy `realtime-client` (`--no-deps`), gửi Ca 4 thêm 2 lần, xem RabbitMQ Queues (`PT2a`), rồi `start grading-worker` xem log (`PT2b`). | `Submission.Api` và `Notification.Api` vẫn sống và nhận bài bình thường (`202 Processing`), nhưng không có ai chấm nên `realtime-client` sẽ hết giờ chờ (15s). Các job sẽ nằm chờ trong hàng đợi bền `edusubmit.grading.jobs`. Khi bật lại `grading-worker`, nó sẽ hút và chấm hết các job theo thứ tự FIFO. | - `realtime-client` nộp `85004` (`Processing`) và sau 15s báo `Qua thoi gian cho thong bao SubmissionGraded`.<br>- 2 lần Ca 4 tạo `85005` và `85006` đều trả `202 Processing`.<br>- Khi bật lại `grading-worker`, log cho thấy chấm lần lượt đúng thứ tự cách nhau 2 giây:<br>  `[02:38:14] Da cham submission 85004: score=8`<br>  `[02:38:16] Da cham submission 85005: score=6`<br>  `[02:38:18] Da cham submission 85006: score=6` | Minh họa rõ **lỗi một phần (partial failure)**: worker chết nhưng `Submission.Api` và `Notification.Api` vẫn chạy, người dùng vẫn nộp bài được (`202`). Bài nộp **không bị mất** vì hàng đợi `edusubmit.grading.jobs` được khai báo **bền (`durable: true`)** và thông điệp `Persistent = true`, nên RabbitMQ giữ lại toàn bộ và giao cho worker chấm đúng thứ tự FIFO khi worker sống lại. |
| **PT3** | EduSubmit: `docker compose stop rabbitmq`, gửi Ca 9 (`POST`) và Ca 1 (`GET /health`) (`PT3a`), `start rabbitmq` chờ ~28s, nộp bài mới (`PT3b`), kiểm tra Ca 6 với mã bài ở bước 2. | Khi RabbitMQ tắt, `POST /api/submissions` sẽ lỗi `500` vì không kết nối được RabbitMQ, nhưng `GET /health` vẫn `200 Healthy` vì `/health` chỉ kiểm tra tiến trình. Khi bật lại RabbitMQ, `Submission.Api` (mở kết nối mới mỗi request) sẽ nộp bài mới bình thường. | - **PT3a:** Ca 9 trả `HTTP 500 Internal Server Error` (tạo `submissionId: 85007` trong bộ nhớ với trạng thái `Processing` trước khi publish lỗi). Ca 1 vẫn trả `HTTP 200 Healthy`. `docker compose ps` chỉ còn 3 service.<br>- **PT3b:** Sau khi bật lại RabbitMQ, `realtime-client` nộp `85008` và nhận điểm `score=8` bình thường.<br>- Bước 6 (`GET /api/submissions/85007`): trả `200 {"submissionId":85007,"status":"Processing"}` (treo vĩnh viễn ở `Processing` vì job không tới được RabbitMQ). | RabbitMQ là **phụ thuộc chung (shared dependency)**. Endpoint `/health` chỉ hỏi "tiến trình còn sống không?" (`Predicate = _ => false`), không kiểm tra RabbitMQ nên vẫn `200 Healthy`. `Submission.Api` mở connection mới mỗi lần gửi nên tự hoạt động lại ngay khi RabbitMQ lên; `Notification.Api` và `Grading.Worker` dùng `RabbitMQ.Client` có `AutomaticRecovery` nên cũng tự kết nối lại. |
| **PT4** | Sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker` trong `compose.yaml`, chạy `docker compose up -d`, chờ 5s xem `ps -a` và `logs` (`PT4`), rồi sửa lại `rabbitmq`. | Trong container Linux, `localhost` là chính container `grading-worker` (không có RabbitMQ ở cổng 5672), nên `grading-worker` sẽ văng ngoại lệ không kết nối được và thoát ngay. | `docker compose ps -a` hiện `edusubmit-dtc245200850-grading-worker-1` ở trạng thái **`Exited (139) 5 seconds ago`**. Log ghi stack trace lỗi kết nối `RabbitMQ.Client.Impl.SocketFactory.OpenAsync` tại `Program.cs:line 20` (`CreateConnectionAsync`). Sau khi sửa lại `rabbitmq`, container `grading-worker` chạy ổn định (`Up`). | Trong Docker Compose, mỗi container là một máy độc lập có network namespace riêng nên `localhost` trỏ về chính container đó. Ở Bài 7 dùng `localhost` chạy được vì các tiến trình chạy trực tiếp trên máy thật cùng dùng chung loopback `localhost:5672`. Trong Docker phải dùng **tên service** (`rabbitmq`) để DNS nội bộ của Compose phân giải đúng địa chỉ container RabbitMQ. |

### Ảnh minh chứng PT1 – PT4
- **PT1a:** ![PT1a](anh/PT1a.png)
- **PT1b:** ![PT1b](anh/PT1b.png)
- **PT2a:** ![PT2a](anh/PT2a.png)
- **PT2b:** ![PT2b](anh/PT2b.png)
- **PT3a:** ![PT3a](anh/PT3a.png)
- **PT3b:** ![PT3b](anh/PT3b.png)
- **PT4:** ![PT4](anh/PT4.png)

---

## 3. Giải thích (3 câu – trả lời bằng số liệu và mã bài nộp thực tế)

### Câu 1: Image và container khác nhau thế nào?
- **Image** là gói chỉ đọc (tĩnh) chứa mã đã biên dịch, .NET runtime và cấu hình — giống như **lớp (`class`)** trong C#. Image được tạo bằng `docker build` / `docker compose build`. Nhờ Dockerfile hai giai đoạn, image chạy thật (`edusubmit/submission-api:bai8` = `342MB`, `edusubmit/grading-worker:bai8` = `302MB`, `opsdemo-dtc245200850-webapi` = `343MB`) nhỏ hơn khoảng 4 lần so với `mcr.microsoft.com/dotnet/sdk:10.0` (`1.3GB`).
- **Container** là một bản thể **đang chạy** (hoặc đã dừng) được tạo ra từ image — giống như **đối tượng (`new`)** trong C#. Mỗi container có tiến trình riêng (`PID=1`), tên máy riêng (mã 12 ký tự), địa chỉ IP riêng và trạng thái (`Up`, `Up (healthy)`, `Exited`). Một image có thể sinh ra nhiều container chạy song song.

Kết quả thực tế lệnh `docker images` trên máy:
```text
REPOSITORY                           TAG                 IMAGE ID       SIZE
edusubmit/analytics-worker           bai8                207e60054fb6   302MB
edusubmit/submission-api             bai8                7de00f4d9343   342MB
edusubmit/grading-worker             bai8                e057efc25892   302MB
edusubmit/realtime-client            bai8                5bc9f3b0adcc   303MB
edusubmit/notification-api           bai8                d105e512f489   342MB
opsdemo-dtc245200850-webapi          latest              765ce291b5b5   343MB
opsdemo-dtc245200850-backendworker   latest              6f5760134ac9   342MB
mcr.microsoft.com/dotnet/sdk         10.0                20ea3ff66cb4   1.3GB
mcr.microsoft.com/dotnet/aspnet      10.0                482bca7e7729   342MB
mcr.microsoft.com/dotnet/runtime     10.0                5248d1fe87c7   301MB
rabbitmq                             3-management        e582c0bc7766   392MB
```

Kết quả thực tế lệnh `docker compose ps` trong `EduSubmitCompose` (cũng minh họa trong ảnh `B4.png`):
```text
NAME                                        IMAGE                             COMMAND                  SERVICE            CREATED         STATUS                   PORTS
edusubmit-dtc245200850-grading-worker-1     edusubmit/grading-worker:bai8     "dotnet Grading.Work…"   grading-worker     4 seconds ago   Up 3 seconds
edusubmit-dtc245200850-notification-api-1   edusubmit/notification-api:bai8   "dotnet Notification…"   notification-api   7 minutes ago   Up 7 minutes (healthy)   0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200850-rabbitmq-1           rabbitmq:3-management             "docker-entrypoint.s…"   rabbitmq           7 minutes ago   Up 2 minutes (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc245200850-submission-api-1     edusubmit/submission-api:bai8     "dotnet Submission.A…"   submission-api     7 minutes ago   Up 7 minutes (healthy)   0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`?
- Trong Docker Compose, mỗi container có không gian mạng (network namespace) riêng biệt như một máy độc lập, nên `localhost` (`127.0.0.1`) bên trong container `grading-worker` trỏ vào **chính container `grading-worker`** chứ không phải máy thật hay container RabbitMQ (ở đó không có dịch vụ nào lắng nghe cổng `5672`).
- Ở Bài 7 dùng `localhost` chạy được vì cả các tiến trình `.NET` và cổng map `5672:5672` của RabbitMQ đều dùng chung loopback trên cùng một máy thật.
- Khi đặt sai `RabbitMq__HostName: localhost` ở **PT4** (xem ảnh `anh/PT4.png`), container `edusubmit-dtc245200850-grading-worker-1` lập tức văng lỗi kết nối (`SocketFactory.OpenAsync` tại `Program.cs:line 20`) và thoát với trạng thái `Exited (139)`. Khi sửa lại thành **tên service** `rabbitmq`, DNS nội bộ của mạng `edusubmit-dtc245200850_default` tự phân giải `rabbitmq` ra đúng IP của container `edusubmit-dtc245200850-rabbitmq-1` nên worker kết nối thành công.

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào?
- Đây là dạng lỗi **bỏ sót khi gửi (send-omission)** thuộc nhóm **Omission failure** trong 5 dạng lỗi theo Tanenbaum: `BackendWorker` đã xử lý xong yêu cầu và tạo task mới, nhưng phản hồi bị mất trên đường về (giả lập bằng `lose-reply` trả `HTTP 500`).
- Vì `StandardResilienceHandler` của `WebApi` mặc định thử lại cả yêu cầu `POST` khi gặp `500`, nó đã gửi lại `POST /api/tasks` thêm một lần nữa (`Thu lai lan 1 sau 1274 ms. Ly do: HTTP 500`).
- **Trên máy của em ở PT1a (không có `Idempotency-Key`):** `jobId = 85002` (`"Nop bai khong co khoa"`) bị tạo thành **2 task trùng nhau** là `taskNo: 2` và `taskNo: 3` (tổng `count` nhảy từ 1 lên 3 trong ảnh `anh/PT1a.png`).
- **Cách `Idempotency-Key` sửa lỗi ở PT1b:** Client gửi kèm header `Idempotency-Key: dtc245200850-bai-01` cho `jobId = 85003` (`"Nop bai co khoa"`), `WebApi` chuyển tiếp header này sang `BackendWorker`. Lần đầu Backend tạo `taskNo: 4` và lưu cặp `(key -> BackendTaskResult)` vào `TaskStore._byKey` rồi giả lập trả `500`; lần retry sau `1323 ms`, Backend thấy khóa `dtc245200850-bai-01` đã tồn tại nên **không tạo task mới** mà trả lại kết quả cũ (`200 OK`, `"replay": true`). Kết quả ở `GET /api/tasks` (ảnh `anh/PT1b.png`) chỉ có đúng **1 task** (`taskNo: 4`) cho `jobId = 85003` (tổng `count = 4`) — đảm bảo **tính lũy đẳng (idempotency)**.

---

## 4. Phần 5 – Bài tập cộng điểm (BT3, BT4)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
1. **`Grading.Worker/Program.cs`:** Bổ sung hàm `CreateConnectionWithRetryAsync` thử kết nối lại RabbitMQ khi khởi động với exponential backoff (`1s, 2s, 4s, 8s`) + jitter ngẫu nhiên (`0–500 ms`). Khi khởi động `grading-worker` trước `rabbitmq`, log ghi nhận rõ quá trình thử lại (`Thu lai lan 1/4 sau 1400 ms...`, `lan 2/4 sau 2282 ms...`, `lan 3/4 sau 4289 ms...`) rồi tự kết nối thành công ngay khi `rabbitmq` lên.
2. **`compose.yaml`:** Thêm `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`.
3. **`Submission.Api/Program.cs`:** Bắt ngoại lệ khi publish job thất bại, gọi `store.MarkFailed(submissionId)` đánh dấu bài `Failed` và trả về `503 Service Unavailable` kèm lý do rõ ràng (`Bai nop 85002 da duoc danh dau Failed. Ly do: BrokerUnreachableException...`).
4. **Vì sao trả `503` tốt hơn `500` cho máy khách có retry?**
   - Mã **`503 Service Unavailable`** mang ngữ nghĩa rõ ràng rằng dịch vụ/hạ tầng phụ thuộc (RabbitMQ) chỉ đang **tạm thời chưa sẵn sàng** và máy khách (hoặc bộ retry như Polly) **nên thử lại sau** một khoảng thời gian (backoff).
   - Ngược lại, mã **`500 Internal Server Error`** thường biểu thị **lỗi chương trình hoặc lỗi logic nội bộ không mong muốn** (bug trong code); nếu máy khách cố retry một lỗi bug cố định sẽ chỉ lãng phí tài nguyên mà vẫn thất bại.
   - Ngoài ra, việc chủ động bắt lỗi, cập nhật trạng thái bài nộp sang `Failed` rồi trả `503` kèm thông điệp chi tiết giúp tránh tình trạng bài nộp bị kẹt im lặng ở `Processing` mãi mãi (như đã thấy ở PT3) và giúp hệ thống giám sát phân biệt ngay lỗi hạ tầng tạm thời với lỗi sập ứng dụng.

### BT4 – Đưa `Analytics.Worker` vào Docker Compose
- Tạo `docker/Analytics.Worker.Dockerfile` (dựa trên `Grading.Worker.Dockerfile`, đổi sang project `Analytics.Worker`) và thêm service `analytics-worker` vào `EduSubmitCompose/compose.yaml` (không sửa `Grading.Worker`).
- Khi nộp bài qua `realtime-client`, `analytics-worker-1` nhận cả 2 sự kiện `submission.received` và `submission.graded` trên exchange `edusubmit.submission.events` và in thống kê `Thong ke: da nhan 1 bai, da cham 1 bai`.

![B7](anh/B7.png)
