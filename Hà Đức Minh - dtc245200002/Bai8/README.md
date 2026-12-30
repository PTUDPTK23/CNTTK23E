# Bài 8 – Vận hành hệ thống phân tán: đa tiến trình, container, quan sát và xử lý lỗi

- **Sinh viên:** Hà Đức Minh
- **MSSV:** `dtc245200002`
- **Mã job / bài nộp cơ sở:** `201`, `202`, ... (`0002` × 100 + 1)

---

## 1. Bảng phá thử PT1–PT4

| Ca | Thao tác | Dự đoán (viết trước khi chạy) | Kết quả thực tế quan sát được | Ảnh | Giải thích (vì sao) |
|---|---|---|---|---|---|
| **PT1** | OpsDemo `lose-reply`: bật lỗi 1 lần, gửi `POST /api/jobs` **không có** `Idempotency-Key` (ca 12–13), rồi bật lại `lose-reply` 1 lần và gửi `POST /api/jobs` **có** `Idempotency-Key: dtc245200002-bai-01` (ca 14–15), kiểm tra `GET /api/tasks` (ca 16). | Khi không có `Idempotency-Key`, WebApi nhận HTTP 500 nên tự động thử lại POST và tạo ra 2 task trùng cho cùng 1 job. Khi có `Idempotency-Key`, lần thử lại sẽ được Backend nhận ra trùng khóa và trả về kết quả cũ, chỉ có 1 task. | **PT1a (không khóa):** `jobId=201` tạo ra **2 task trùng** trong Backend: `task #1` (`done: true`) và `task #2` (`done: false`), đều có `jobId: 201`. WebApi log `Thu lai lan 1 sau 1050 ms. Ly do: HTTP 500` rồi trả `201` sau `1066 ms`.<br>**PT1b (có khóa `dtc245200002-bai-01`):** `jobId=202` chỉ tạo **1 task** (`task #3`). Lần gọi đầu Backend xử lý xong `task #3` rồi giả lập mất phản hồi (500); WebApi thử lại sau `872 ms`, Backend log `TRUNG KHOA - tra lai ket qua cu` và trả `200` với `replay: true`. Tổng `GET /api/tasks` có `count: 3`. | ![](anh/PT1a.png)<br>![](anh/PT1b.png) | Đây là lỗi **bỏ sót khi gửi (send-omission)** theo Tanenbaum: Backend đã xử lý xong nhưng phản hồi bị mất (trả 500). Client/WebApi không phân biệt được server chưa làm hay đã làm mà mất phản hồi nên **thử lại POST** (`AddStandardResilienceHandler` mặc định retry cả POST). Vì `POST` không **lũy đẳng**, gọi 2 lần tạo 2 task trùng. Khi gắn `Idempotency-Key`, Backend tra kho khóa cũ và **khóa cũ → kết quả cũ** (`replay: true`), đạt ngữ nghĩa chính xác một lần. |
| **PT2** | EduSubmit: `docker compose stop grading-worker`, chạy `realtime-client --no-deps`, gửi ca 4 thêm 2 lần, xem RabbitMQ Queues, sau đó `docker compose start grading-worker` và xem log. | API vẫn nhận bài và trả 202 `Processing`, máy khách SignalR sẽ hết giờ chờ vì không có worker chấm. Các bài nộp nằm chờ trong RabbitMQ, không bị mất; khi bật lại worker thì chấm đủ theo thứ tự. | `realtime-client` nộp `submission 203` (`Processing`) và hết 15s báo `Qua thoi gian cho thong bao SubmissionGraded.` Hai lần gửi tiếp theo tạo `204` và `205` (đều `202 Processing`). Trên RabbitMQ, hàng đợi `edusubmit.grading.jobs` có `consumers=0` và giữ các job chờ. Sau khi `docker compose start grading-worker`, worker chấm đủ cả 3 bài **đúng thứ tự**: `203` (02:22:23, `score=8`), `204` (02:22:25, `score=3`), `205` (02:22:27, `score=3`). | ![](anh/PT2a.png)<br>![](anh/PT2b.png) | Đây là **lỗi một phần** (partial failure): `grading-worker` chết nhưng `submission-api`, `notification-api` và `rabbitmq` vẫn hoạt động bình thường. Nhờ **hàng đợi durable** (`edusubmit.grading.jobs`, `Persistent = true`) tách rời API và worker về thời gian, bài nộp không bị mất mà nằm chờ trong hàng đợi; khi worker sống lại sẽ tiêu thụ và chấm đúng thứ tự FIFO. |
| **PT3** | EduSubmit: `docker compose stop rabbitmq`, gửi ca 9 (`POST /api/submissions`) và ca 1 (`GET /health`), xem `docker compose ps`, rồi `docker compose start rabbitmq` và nộp bài mới. | Khi RabbitMQ dừng, `POST /api/submissions` sẽ lỗi 500 vì không publish được lên RabbitMQ, nhưng `/health` vẫn trả 200 vì tiến trình API vẫn sống. Khi bật lại RabbitMQ, các dịch vụ tự kết nối lại và nộp bài mới thành công. | Khi `rabbitmq` dừng: ca 9 (`POST /api/submissions`) trả **500** (tạo `submissionId=206`), nhưng ca 1 (`GET :5200/health`) vẫn trả **200 Healthy**, và `docker compose ps` vẫn báo `submission-api`, `notification-api` `Up (healthy)` và `grading-worker` `Up`. Sau khi `docker compose start rabbitmq` (~25s), `realtime-client` nộp bài mới `207` và nhận điểm `score=8` qua SignalR. Tuy nhiên bài `206` gửi lúc RabbitMQ tắt vẫn kẹt mãi ở `{"submissionId":206,"status":"Processing"}`. | ![](anh/PT3a.png)<br>![](anh/PT3b.png) | RabbitMQ là **phụ thuộc chung** của toàn hệ thống. Endpoint `/health` chỉ là **kiểm tra nông** (chỉ hỏi tiến trình API còn sống không, không kiểm tra kết nối RabbitMQ), nên Docker vẫn báo `healthy` dù API không làm việc được. Khi RabbitMQ chạy lại, `RabbitMQ.Client` trong các dịch vụ nền **tự khôi phục kết nối** cho các bài mới, nhưng bài `206` gửi lúc RabbitMQ chết chưa từng vào hàng đợi nên bị kẹt trạng thái. |
| **PT4** | EduSubmit: sửa tạm `compose.yaml` đặt `RabbitMq__HostName: localhost` cho `grading-worker`, `docker compose up -d`, xem `docker compose ps -a` và `logs grading-worker`, sau đó sửa lại `rabbitmq`. | `grading-worker` sẽ cố kết nối RabbitMQ tại `127.0.0.1:5672` (chính container của nó), bị từ chối kết nối, ném ngoại lệ chưa bắt và thoát với trạng thái `Exited`. | `docker compose ps -a` báo `edusubmit-dtc245200002-grading-worker-1 Exited (139) 4 seconds ago`. Log ghi nhận: `BrokerUnreachableException: None of the specified endpoints were reachable ---> ConnectFailureException: Connection failed, host 127.0.0.1:5672 ---> SocketException (111): Connection refused` tại `Program.cs:line 20`. Sau khi sửa lại `rabbitmq` và `up -d`, container chạy `Up` bình thường. | ![](anh/PT4.png) | **Trong container, `localhost` là chính container đó**, không phải máy thật hay container khác. Ở Bài 7, mọi tiến trình chạy chung trên máy thật nên `localhost:5672` trỏ đúng vào RabbitMQ. Trong Docker Compose, các container giao tiếp qua mạng nội bộ bằng **tên service** (`rabbitmq`), nên đặt `localhost` làm worker gọi vào chính nó (không có RabbitMQ) và sập ngay lúc khởi động (`Exited`). |

---

## 2. Trả lời 3 câu giải thích

### Câu 1: Image và container khác nhau thế nào? Dùng chính 2 lệnh `docker images` và `docker compose ps` trên máy em để minh họa.
- **Image** là bản thiết kế tĩnh, chỉ đọc (giống `class` trong C#), chứa mã đã biên dịch, .NET runtime và cấu hình đóng gói từ `Dockerfile`.
- **Container** là một thực thể đang chạy (hoặc đã dừng) được tạo ra từ image (giống đối tượng `new` trong C#), có tiến trình riêng, hệ thống tệp riêng, tên máy riêng và địa chỉ IP riêng trong mạng Docker. Một image có thể tạo ra nhiều container.

Kết quả thực tế trên máy (`dtc245200002`):

```text
> docker images
edusubmit/realtime-client            bai8           303MB
edusubmit/submission-api             bai8           342MB
edusubmit/notification-api           bai8           342MB
edusubmit/grading-worker             bai8           302MB
opsdemo-dtc245200002-webapi          latest         343MB
opsdemo-dtc245200002-backendworker   latest         342MB
mcr.microsoft.com/dotnet/sdk         10.0           1.3GB
mcr.microsoft.com/dotnet/aspnet      10.0           342MB
mcr.microsoft.com/dotnet/runtime     10.0           301MB
rabbitmq                             3-management   392MB
```

```text
> docker compose ps
NAME                                        IMAGE                             COMMAND                  SERVICE            CREATED         STATUS                        PORTS
edusubmit-dtc245200002-grading-worker-1     edusubmit/grading-worker:bai8     "dotnet Grading.Work…"   grading-worker     6 seconds ago   Up 5 seconds                  
edusubmit-dtc245200002-notification-api-1   edusubmit/notification-api:bai8   "dotnet Notification…"   notification-api   3 minutes ago   Up 3 minutes (healthy)        0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200002-rabbitmq-1           rabbitmq:3-management             "docker-entrypoint.s…"   rabbitmq           3 minutes ago   Up About a minute (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc245200002-submission-api-1     edusubmit/submission-api:bai8     "dotnet Submission.A…"   submission-api     3 minutes ago   Up 3 minutes (healthy)        0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```

---

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`?
- Trong Docker Compose, mỗi container là một máy ảo cô lập có network namespace riêng, nên `localhost` (`127.0.0.1`) bên trong container `grading-worker` trỏ vào **chính container `grading-worker`**, không phải container `rabbitmq`.
- Docker Compose tạo một mạng nội bộ (`edusubmit-dtc245200002_default`) kèm DNS nội bộ phân giải **tên service** (`rabbitmq`) thành địa chỉ IP của container RabbitMQ.
- Dẫn chứng ở **PT4** (`anh/PT4.png`): khi đổi tạm `RabbitMq__HostName: localhost`, container `edusubmit-dtc245200002-grading-worker-1` kết nối tới `127.0.0.1:5672`, gặp `SocketException (111): Connection refused` và thoát ngay với `Exited (139)`.

---

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào? Nêu số task và mã job thật trên máy em.
- Một job thành hai task là hệ quả của lỗi **bỏ sót khi gửi (send-omission)** kết hợp với cơ chế **retry** trên thao tác `POST` không lũy đẳng: Backend đã xử lý xong nhưng cố tình trả `HTTP 500` (giả lập mất phản hồi), khiến `WebApi` tự động gửi lại yêu cầu `POST /api/tasks` và tạo thêm bản sao.
- `Idempotency-Key` sửa bằng cách gắn một khóa duy nhất cho mỗi yêu cầu nghiệp vụ; `BackendWorker` lưu ánh xạ `key -> BackendTaskResult` trong `ConcurrentDictionary`. Khi nhận yêu cầu trùng khóa, Backend không tạo task mới mà trả lại kết quả cũ (`replay: true`, HTTP 200).
- Số liệu thật trên máy (`dtc245200002`):
  - **PT1a (không có `Idempotency-Key`):** `jobId = 201` tạo ra **2 task** (`taskNo: 1` với `done: true`, và `taskNo: 2` với `done: false`).
  - **PT1b (có `Idempotency-Key: dtc245200002-bai-01`):** `jobId = 202` chỉ tạo **1 task** (`taskNo: 3`); lần thử lại sau `872 ms` trả về `taskNo: 3` với `replay: true`. Tổng `GET /api/tasks` trả về `count: 3`.

---

## 3. Bài tập cộng điểm (BT3 & BT4)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
1. **`Grading.Worker/Program.cs`:** Thêm vòng lặp thử kết nối lại tối đa 6 lần với exponential backoff (1, 2, 4, 8 giây) + jitter ngẫu nhiên khi kết nối RabbitMQ lần đầu thất bại.
   - Log thật khi thử lại:
     ```text
     [dtc245200002] Chua ket noi duoc RabbitMQ 'rabbitmq' (lan 1/6). Thu lai sau 1.3 s...
     [dtc245200002] Chua ket noi duoc RabbitMQ 'rabbitmq' (lan 2/6). Thu lai sau 2.5 s...
     [dtc245200002] Chua ket noi duoc RabbitMQ 'rabbitmq' (lan 3/6). Thu lai sau 4.3 s...
     [dtc245200002] Chua ket noi duoc RabbitMQ 'rabbitmq' (lan 4/6). Thu lai sau 8.1 s...
     ```
2. **`compose.yaml`:** Thêm `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`.
3. **`Submission.Api/Program.cs`:** Bắt lỗi khi publish lên RabbitMQ (`BrokerUnreachableException`, `ConnectFailureException`, `SocketException`), đánh dấu bài `Failed` (`store.MarkFailed(submissionId)`) và trả về `503 Service Unavailable` kèm `retryAfterSeconds: 5`:
   - Kết quả thật khi dừng RabbitMQ:
     - `POST :5200/api/submissions` → `503`: `{"title":"Hang doi tam thoi khong san sang","detail":"Bai 202 chua duoc nhan cham do hang doi tam thoi gian doan. Vui long thu lai sau.","retryAfterSeconds":5}`
     - `GET :5200/api/submissions/202` → `{"submissionId":202,"status":"Failed"}`
   - **Vì sao 503 tốt hơn 500 cho máy khách có retry:** Mã `503 Service Unavailable` báo hiệu dịch vụ/hàng đợi chỉ đang quá tải hoặc gián đoạn **tạm thời** ("thử lại sau" kèm `retryAfterSeconds`), giúp máy khách áp dụng retry có backoff hợp lý và đánh dấu trạng thái `Failed` rõ ràng thay vì kẹt `Processing`. Ngược lại, `500 Internal Server Error` mang nghĩa lỗi chương trình/ngoại lệ không mong muốn bên trong server, khiến máy khách không biết có nên thử lại hay không.

### BT4 – Thêm dịch vụ mới `Analytics.Worker`
- Tạo `docker/Analytics.Worker.Dockerfile` và thêm service `analytics-worker` vào `compose.yaml` (không sửa `Grading.Worker` hay `Notification.Api`).
- Kết quả log thật:
  ```text
  analytics-worker-1 | [dtc245200002] Analytics.Worker dang nghe submission.received + submission.graded
  analytics-worker-1 | [dtc245200002] [02:26:09] submission.received  {"SubmissionId":201,...}
  analytics-worker-1 | [dtc245200002]     Thong ke: da nhan 1 bai, da cham 0 bai
  analytics-worker-1 | [dtc245200002] [02:26:11] submission.graded  {"SubmissionId":201,...,"Score":8,...}
  analytics-worker-1 | [dtc245200002]     Thong ke: da nhan 1 bai, da cham 1 bai
  ```
- Bindings trên exchange `edusubmit.submission.events` có đủ cả `edusubmit.analytics.submission-events` (`submission.received`, `submission.graded`) và `edusubmit.notifications.submission-graded` (`submission.graded`).
