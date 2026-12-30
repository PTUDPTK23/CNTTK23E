# Bài 8: Vận hành hệ thống phân tán — Docker Compose, quan sát và xử lý lỗi
- Họ và tên: Phan Quang Tùng
- MSSV: DTC245200250
- Lớp: CNTT K23E

## Giải thích

### Câu 1: Vì sao cần cấu hình phân lớp theo thứ tự ưu tiên, và vì sao trong Docker Compose các dịch vụ gọi nhau bằng tên service thay vì `localhost`?
- **Cấu hình phân lớp (layered configuration):** .NET nạp cấu hình theo thứ tự tăng dần mức độ ưu tiên: `appsettings.json` → `appsettings.{Environment}.json` → biến môi trường (`AddEnvironmentVariables("DEMO_")`) → đối số dòng lệnh (`AddCommandLine(args)`). Nguồn nạp sau sẽ ghi đè nguồn nạp trước. Nhờ đó cùng một mã nguồn (`WebApi`, `Submission.Api`, `Grading.Worker`...) chạy được trên máy cá nhân (`BackendUrl=http://localhost:5100`, `RunMode=appsettings.json`), khi thử nghiệm bằng biến môi trường (`DEMO_RunMode=bien-moi-truong`), bằng đối số dòng lệnh (`--RunMode=dong-lenh`) hay trong Docker Compose (`BackendUrl=http://backendworker:8080`, `DEMO_RunMode=docker-compose`) mà **không cần sửa lại một dòng code hay biên dịch lại**.
- **Vì sao không dùng `localhost` trong container:** Mỗi container là một không gian mạng độc lập (giống một máy riêng với `Environment.MachineName` là mã container 12 ký tự như `c1afaf877b01`, `851e3595d294`). Bên trong container `webapi` hay `grading-worker`, `localhost` trỏ về chính container đó — không có `BackendWorker` hay `RabbitMQ` nào đang lắng nghe trên cổng `5100`/`5672` của nó. Docker Compose tự tạo một mạng nội bộ kèm DNS nội bộ dùng **tên service** (`backendworker`, `rabbitmq`, `submission-api`, `notification-api`) để phân giải sang IP container đích cùng cổng bên trong (`8080`, `5672`).

### Câu 2: Phân biệt `/health` và `/health/ready`, vai trò của `condition: service_healthy` và cấu hình timeout + retry cho `HttpClient`
- **`/health` (Liveness — "còn sống không?"):** Chỉ kiểm tra bản thân tiến trình web còn phản hồi HTTP `200 Healthy` hay không (`Predicate = _ => false`). Docker `HEALTHCHECK` gọi lệnh tự khám `dotnet WebApi.dll --health` (vì image `aspnet:10.0` không có sẵn `curl`) để đánh dấu container `(healthy)`. Khi dịch vụ phụ thuộc tắt (Backend hoặc RabbitMQ tắt), `/health` vẫn trả `200 Healthy` để Docker không khởi động lại nhầm tiến trình vẫn còn sống.
- **`/health/ready` (Readiness — "có làm được việc không?"):** Chạy thêm các kiểm tra gắn nhãn `ready` (`BackendReachableCheck` dùng `HttpClient` riêng `BackendNoRetry`, hỏi `/health` của Backend 1 lần không retry). Khi Backend tắt, `/health` vẫn `200 Healthy` nhưng `/health/ready` trả `503 Unhealthy`.
- **`depends_on` với `condition: service_healthy` và `check_port_connectivity`:** Dạng ngắn `depends_on` chỉ chờ container vừa khởi chạy, chưa chắc cổng ứng dụng đã sẵn sàng nhận kết nối. Với `condition: service_healthy` kết hợp `rabbitmq-diagnostics -q check_port_connectivity` (kiểm tra thực sự mở cổng AMQP `5672`, chính xác hơn `ping`), các dịch vụ .NET chỉ khởi động sau khi RabbitMQ thực sự sẵn sàng nhận kết nối.
- **Timeout + Retry đúng cách (`AddStandardResilienceHandler`):**
  - **Không đặt `client.Timeout = 5s`** trên `HttpClient` vì `HttpClient.Timeout` bao trùm toàn bộ chuỗi thử lại và sẽ cắt ngang giữa chừng. Thay vào đó tách hai đồng hồ: `AttemptTimeout = 2s` (cho từng lần thử) và `TotalRequestTimeout = 15s` (cho cả chuỗi tối đa 1 lần đầu + 3 lần thử lại).
  - Dùng **Exponential Backoff** (`Delay = 1s`, chờ tăng dần ~1s, ~2s, ~4s) kết hợp **Jitter (`UseJitter = true`)** để cộng/trừ nhiễu ngẫu nhiên (ví dụ `875 ms`, `1826 ms`), tránh hiện tượng hàng nghìn máy khách đồng loạt thử lại cùng một thời điểm (thundering herd).

### Câu 3: Rủi ro khi retry `POST` với lỗi mất phản hồi (`lose-reply`), vai trò `Idempotency-Key`, dừng êm `SIGTERM` so với `SIGKILL` và lợi ích Dockerfile nhiều giai đoạn
- **Lỗi mất phản hồi (`lose-reply` — send-omission) và tính lũy đẳng (`Idempotency-Key`):** Khi Backend đã tạo task xong nhưng phản hồi bị mất (giả lập trả `500`), `StandardResilienceHandler` tự động thử lại `POST /api/tasks`. Nếu **không có `Idempotency-Key`**, yêu cầu thử lại tạo thêm một bản ghi trùng lặp (1 job thành 2 task). Khi máy khách đính kèm header **`Idempotency-Key: dtc245200250-bai-01`**, Backend tra cứu bảng khóa đã xử lý, nhận ra khóa trùng và trả về kết quả cũ (`200 OK`, `replay: true`) mà **không tạo thêm task thứ hai** — đảm bảo tính lũy đẳng (idempotency).
- **Dừng êm (`docker stop` / `SIGTERM`) so với giết ngay (`docker kill` / `SIGKILL`):**
  - `docker stop` gửi tín hiệu **`SIGTERM`** và chờ tối đa `stop_grace_period: 10s` (ứng dụng .NET đặt `ShutdownTimeout = 8s`). .NET gọi `DemoWorkerService.StopAsync`, xử lý nốt task còn tồn, ghi log `[dtc245200250] Worker dang dung (SIGTERM)... Tam biet!` rồi thoát êm với **mã thoát `0`**.
  - `docker kill` gửi **`SIGKILL`**, chấm dứt tiến trình ngay lập tức mà không chạy `StopAsync`, container thoát với **mã thoát `137`** (`128 + 9`).
- **Dockerfile nhiều giai đoạn (multi-stage build):** Giai đoạn 1 dùng `mcr.microsoft.com/dotnet/sdk:10.0` (~1,3 GB) để `restore` (tận dụng layer cache khi chỉ sửa code) và `publish`. Giai đoạn 2 chỉ chép kết quả `/app` sang `mcr.microsoft.com/dotnet/aspnet:10.0` (~342 MB cho API) hoặc `mcr.microsoft.com/dotnet/runtime:10.0` (~302 MB cho worker/client), giảm ~4 lần dung lượng image và không mang mã nguồn hay trình biên dịch vào môi trường chạy.

---

## Minh chứng chạy đúng (B1 – B7)

- **B1 (O3 – Chạy tay `BackendWorker` :5100 + `WebApi` :5000 + `GET /api/status` trả `200`, `webapi` và `backend` cùng máy `AMBROSE`, `elapsedMs: 211`):**
![B1](anh/B1.png)

- **B2 (O8 – `OpsDemo` trong Docker Compose: `docker compose ps` thấy 2 container `opsdemo-dtc245200250-...` đều `(healthy)`, `GET /api/config` trả `runMode: docker-compose`, `backendUrl: http://backendworker:8080`):**
![B2](anh/B2.png)

- **B3 (O9 – Bật lỗi `fail x2` trên Backend, `GET /api/status` vẫn trả `200` sau `elapsedMs: 2795`, log `webapi-1` hiện rõ `Thu lai lan 1 sau 875 ms` và `Thu lai lan 2 sau 1826 ms` mang `[dtc245200250]`):**
![B3](anh/B3.png)

- **B4 (E5 – `EduSubmitCompose`: `docker compose ps` thấy 5 container `edusubmit-dtc245200250-...` đang `Up`, gồm `submission-api`, `notification-api`, `rabbitmq` ở trạng thái `(healthy)` và 2 worker `grading-worker`, `analytics-worker` không mở cổng ra ngoài):**
![B4](anh/B4.png)

- **B5 (E6 – `docker compose run --rm realtime-client` kết nối `http://notification-api:8080/hubs/submissions`, nộp bài `25001` nhận `score=8` qua SignalR; trang quản trị RabbitMQ `rabbit@rmq-dtc245200250` tab `Connections` thấy đầy đủ `Grading.Worker-dtc245200250`, `Notification.Api-dtc245200250`, `Analytics.Worker-dtc245200250`):**
![B5](anh/B5.png)

- **B6 (E7 – Kiểm thử API qua `EduSubmitCompose`: `GET /` trên `Notification.Api` trả mã container `machine: e27570106005`; nộp bài `25002` nhận `202 Processing`, đọc `/notifications` nhận `200 Graded` với `score: 8`, `studentId: dtc245200250`, và `GET /api/submissions/25002` vẫn giữ `Processing` đúng thiết kế Bài 7):**
![B6](anh/B6.png)

- **B7 (Phần 5 – BT4 mở rộng: `Analytics.Worker` chạy trong Docker Compose nhận đủ sự kiện `submission.received` + `submission.graded` với thống kê `da nhan 2 bai, da cham 2 bai`; tab `Exchanges` → `edusubmit.submission.events` → `Bindings` hiển thị song song `edusubmit.analytics.submission-events` và `edusubmit.notifications.submission-graded`):**
![B7](anh/B7.png)

---

## Toàn bộ ảnh minh chứng phá thử (PT1 – PT4)

- **PT1a (OpsDemo – `lose-reply` KHÔNG có `Idempotency-Key`):**
![PT1a](anh/PT1a.png)

- **PT1b (OpsDemo – `lose-reply` CÓ `Idempotency-Key: dtc245200250-bai-01`):**
![PT1b](anh/PT1b.png)

- **PT2a (EduSubmit – Dừng `grading-worker`, `realtime-client --no-deps` quá giờ 15s, 3 bài tồn trên `edusubmit.grading.jobs` với `Ready=3`):**
![PT2a](anh/PT2a.png)

- **PT2b (EduSubmit – Khởi động lại `grading-worker`, chấm đủ 3 bài tồn `25003`, `25004`, `25005` theo thứ tự):**
![PT2b](anh/PT2b.png)

- **PT3a (EduSubmit – Dừng `rabbitmq`, ca 9 trả `503` + `status: Failed` theo BT3, `/health` vẫn `200 Healthy`):**
![PT3a](anh/PT3a.png)

- **PT3b (EduSubmit – Khởi động lại `rabbitmq`, các dịch vụ tự kết nối lại và `realtime-client` chấm thành công bài mới `25007`):**
![PT3b](anh/PT3b.png)

- **PT4 (EduSubmit – Sửa `RabbitMq__HostName: localhost` cho `grading-worker`, log báo `BrokerUnreachableException` và retry backoff; sau đó khôi phục về `rabbitmq`):**
![PT4](anh/PT4.png)

---

## Bảng phá thử

| Ca | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| PT1 | Trên OpsDemo (Compose): bật `lose-reply` 1 lần rồi gửi `POST /api/jobs` không có `Idempotency-Key` (ca 13) và xem `GET /api/tasks` (ca 16); sau đó bật lại `lose-reply` 1 lần, gửi `POST /api/jobs` có `Idempotency-Key: dtc245200250-bai-01` (ca 15) và xem lại `GET /api/tasks`. | Khi Backend xử lý xong rồi mới trả `500`, WebApi sẽ tự động retry `POST`. Ca 13 không có khóa sẽ bị tạo trùng 2 task; ca 15 có `Idempotency-Key` chỉ tạo đúng 1 task. | **PT1a (ca 13):** `webapi-1` nhận `HTTP 500`, retry sau `855 ms` → nhận `201` (`elapsedMs: 879`, `replay: false`); `GET /api/tasks` có **`count: 2`** với cả `taskNo: 1` và `taskNo: 2` đều mang `jobId: 25001`. **PT1b (ca 15):** `webapi-1` nhận `HTTP 500`, retry sau `766 ms` → nhận **`200`** (`elapsedMs: 777`, `replay: true`); `GET /api/tasks` có **`count: 3`**, chỉ tạo duy nhất `taskNo: 3` cho `jobId: 25002`. | `lose-reply` là lỗi **bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi phân tán: công việc đã thực hiện nhưng phản hồi bị mất. Vì `StandardResilienceHandler` thử lại cả `POST`, yêu cầu không có khóa bị thực thi 2 lần (trùng dữ liệu). Header **`Idempotency-Key`** giúp Backend nhận ra yêu cầu gửi lại và trả kết quả cũ (`replay: true`), đảm bảo tính **lũy đẳng**. | ![PT1a](anh/PT1a.png) ![PT1b](anh/PT1b.png) |
| PT2 | Trên EduSubmitCompose: chạy `docker compose stop grading-worker`, sau đó chạy `docker compose run --rm --no-deps realtime-client`, gửi thêm 2 lần `POST /api/submissions` (ca 4), mở RabbitMQ tab `Queues`; cuối cùng `docker compose start grading-worker` và xem `docker compose logs grading-worker`. | `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn sống nên nộp bài vẫn trả `202`, nhưng `realtime-client` chờ quá 15 giây không thấy điểm và bài nộp nằm chờ trên hàng đợi bền `edusubmit.grading.jobs`. Khi bật lại worker, cả 3 bài sẽ được chấm lần lượt không mất bài nào. | **PT2a:** `realtime-client` nộp bài `25003` (`Processing`) rồi báo `Qua thoi gian cho thong bao SubmissionGraded` sau 15 giây; 2 POST tiếp theo nhận `202` với `submissionId: 25004` và `25005`. Tab `Queues` trên `rabbit@rmq-dtc245200250` cho thấy hàng đợi bền (`D`) `edusubmit.grading.jobs` có **`Ready = 3`, `Unacked = 0`, `Total = 3`**. **PT2b:** Sau `start grading-worker`, worker tự kết nối và chấm lần lượt cả 3 bài theo đúng thứ tự FIFO: `25003` (`score=8`, `02:34:40`), `25004` (`score=3`, `02:34:42`), `25005` (`score=3`, `02:34:44`). | Đây là biểu hiện rõ của **lỗi một phần (partial failure)**: dịch vụ chấm tắt nhưng API nhận bài và thông báo vẫn hoạt động bình thường. Nhờ dùng hàng đợi bền (**durable queue**) và tin nhắn **persistent**, không có bài nộp nào bị mất; dùng `--no-deps` tránh việc Compose tự khởi động lại `grading-worker` khi chạy `realtime-client`. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Trên EduSubmitCompose: chạy `docker compose stop rabbitmq`, gửi ca 9 (`POST /api/submissions`), ca 1 (`GET /health`), ca 6 (`GET /api/submissions/25006`) và chạy `docker compose ps`; sau đó chạy `docker compose start rabbitmq`, chờ ~25 giây rồi chạy `docker compose run --rm realtime-client`. | RabbitMQ là phụ thuộc chung nên nộp bài lúc RabbitMQ tắt sẽ thất bại (`503` + `Failed` theo BT3), nhưng `/health` của `Submission.Api` vẫn `200 Healthy`. Khi bật lại RabbitMQ, các dịch vụ tự kết nối lại và nộp bài mới chấm bình thường. | **PT3a:** Ca 9 trả **`HTTP 503`** (`"title":"RabbitMQ khong san sang"`, `"submissionId":25006`, `"status":"Failed"`, lỗi `BrokerUnreachableException`); ca 6 (`GET /api/submissions/25006`) xác nhận `{"submissionId":25006,"status":"Failed"}`; ca 1 (`GET /health`) vẫn trả **`200 Healthy`** và `docker compose ps` vẫn hiển thị `submission-api-1`, `notification-api-1` ở trạng thái `(healthy)`. **PT3b:** Sau khi bật lại `rabbitmq`, các worker/API tự phục hồi kết nối (`AutomaticRecoveryEnabled = true`) và `realtime-client` nộp bài `25007` nhận `score=8` qua SignalR sau 2 giây. | RabbitMQ là **phụ thuộc chung** của toàn bộ luồng bất đồng bộ. Endpoint `/health` chỉ kiểm tra tiến trình còn sống (**liveness**), không kiểm tra kết nối RabbitMQ nên vẫn `Healthy`. Với xử lý lỗi ở BT3, bài `25006` lúc RabbitMQ tắt không bị treo ở `Processing` mà chuyển sang `Failed` kèm mã `503` rõ ràng cho người dùng. | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| PT4 | Trong `EduSubmitCompose/compose.yaml`, sửa tạm `RabbitMq__HostName: rabbitmq` của `grading-worker` thành `localhost`, chạy `docker compose up -d`, xem `docker compose ps -a` và `docker compose logs grading-worker`; sau đó sửa lại `rabbitmq` và `docker compose up -d` để khôi phục. | `grading-worker` sẽ không kết nối được RabbitMQ vì `localhost` trong container trỏ vào chính container worker chứ không phải container `rabbitmq`, sinh lỗi `BrokerUnreachableException`. | `compose.yaml:52` hiển thị `RabbitMq__HostName: localhost`; `docker compose logs grading-worker` ghi rõ lỗi `BrokerUnreachableException` khi kết nối `localhost` và thực hiện retry tăng dần (`Thu lai lan 1/4 sau 1489 ms...`, `Thu lai lan 2/4 sau 2146 ms...` theo BT3), sau khi hết số lần thử sẽ thoát lỗi và `restart: on-failure` kích hoạt. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, `edusubmit-dtc245200250-grading-worker-1` trở lại `Up` bình thường. | Trong Bài 7, mọi tiến trình chạy trực tiếp trên cùng máy chủ Windows nên `localhost:5672` trỏ đúng vào RabbitMQ. Trong Docker Compose, mỗi container có mạng riêng nên `localhost` là chính container đó; bắt buộc dùng **tên service** (`rabbitmq`) để DNS nội bộ của Docker Compose định tuyến đúng sang container RabbitMQ. | ![PT4](anh/PT4.png) |

---

## Bài tập mở rộng (BT3 & BT4)

### BT3 — Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
1. **Retry kết nối RabbitMQ (Exponential Backoff + Jitter):** Trong `Grading.Worker`, `Notification.Api` và `Analytics.Worker`, triển khai `ConnectWithRetryAsync` thử lại với độ trễ tăng dần `[1, 2, 4, 8]` giây cộng jitter ngẫu nhiên (`100–500 ms`), đồng thời bật `AutomaticRecoveryEnabled = true` để tự động nối lại khi RabbitMQ khởi động lại (xác minh trong `PT3b` và `PT4`).
2. **Tự khởi động lại trong `compose.yaml`:** Bổ sung `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`.
3. **Xử lý lỗi gửi job ở `Submission.Api`:** Bắt `BrokerUnreachableException` / `AlreadyClosedException`, gọi `store.MarkFailed(submissionId)` và trả về `503 Service Unavailable` kèm thông báo JSON rõ ràng (`submissionId`, `status: "Failed"`, lý do lỗi — xác minh trực tiếp trong `PT3a`).

### BT4 — Đưa dịch vụ mới `Analytics.Worker` vào Docker Compose
- Tạo [docker/Analytics.Worker.Dockerfile](EduSubmitCompose/docker/Analytics.Worker.Dockerfile) (multi-stage với `sdk:10.0` và `runtime:10.0`) và khai báo service `analytics-worker` trong [EduSubmitCompose/compose.yaml](EduSubmitCompose/compose.yaml) (không sửa nghiệp vụ của `Grading.Worker` hay `Notification.Api`).
- Xác minh trên `B4.png` (`edusubmit-dtc245200250-analytics-worker-1 Up`) và `B7.png` (log `Analytics.Worker` thống kê `da nhan 2 bai, da cham 2 bai`; tab `Exchanges` → `edusubmit.submission.events` → `Bindings` hiển thị đầy đủ binding cho cả `edusubmit.analytics.submission-events` và `edusubmit.notifications.submission-graded`).
