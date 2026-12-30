# Bài 8 – Vận hành hệ thống phân tán: Nhiều tiến trình, Docker Compose, Quan sát và Xử lý lỗi (PI 8.2 – 8.3)

## Thông tin sinh viên
- **Họ và tên:** Bùi Thị Ngọc Hoa
- **Mã sinh viên (MSSV):** `dtc245200039`
- **Mã job / mã bài nộp bắt đầu:** `3901` (`0039 × 100 + 1`)
- **Tên project Docker Compose:** `opsdemo-dtc245200039` (Phần 2), `edusubmit-dtc245200039` (Phần 3)
- **Tên node RabbitMQ:** `rabbit@rmq-dtc245200039`
- **Môi trường:** `.NET 10.0.403`, Docker Desktop `4.88.1` (Engine `29.7.2`), `rabbitmq:3-management`, Windows PowerShell.
- **Tài liệu vận hành (Runbook):** Xem chi tiết tại [VAN-HANH.md](VAN-HANH.md).

---

## 1. Bảng bằng chứng chạy đúng (`B1` – `B7`)
*(Tất cả ảnh định dạng PNG, đặt trong `anh/`, chụp từ kết quả chạy thật trên máy với MSSV `dtc245200039`).*

| Mã ảnh | Phần / Bước | Thao tác & Kết quả thực tế | Ảnh |
|---|---|---|---|
| **B1** | Phần 2 – Bước O3 | Chạy tay 2 terminal `dotnet run` (`BackendWorker :5100`, `WebApi :5000`), gửi Ca 4 (`GET /api/status`) nhận `200 OK`, `"student":"dtc245200039"`, `"elapsedMs":113`, cả `webapi` và `backend.backend` đều là `LAPTOP-EALQ4BKD`. | ![B1](anh/B1.png) |
| **B2** | Phần 2 – Bước O8 | Chạy `docker compose up -d --build` và `docker compose ps`: 2 container `opsdemo-dtc245200039-backendworker-1` và `opsdemo-dtc245200039-webapi-1` đều `Up (healthy)`. Ca 3 (`/api/config`) trả `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"`, `"machine":"c0d3d8f3afe9"`. | ![B2](anh/B2.png) |
| **B3** | Phần 2 – Bước O9 | Bật `fail x 2` (Ca 5), gửi Ca 6 (`GET /api/status`): vẫn nhận `200 OK` với `"elapsedMs":1872`, `"calls":3`. Log `webapi` ghi rõ `[dtc245200039] Thu lai lan 1 sau 1306 ms. Ly do: HTTP 503` và `Thu lai lan 2 sau 219 ms. Ly do: HTTP 503` (backoff + jitter). | ![B3](anh/B3.png) |
| **B4** | Phần 3 – Bước E5 | Chạy `docker compose --profile client build`, `docker compose up -d` và `docker compose ps`: đủ 4 container `edusubmit-dtc245200039-*` (`submission-api`, `notification-api`, `rabbitmq` đều `healthy`; `grading-worker` `Up` không mở cổng ra ngoài). | ![B4](anh/B4.png) |
| **B5** | Phần 3 – Bước E6 | Chạy `docker compose run --rm realtime-client`: kết nối SignalR qua `http://notification-api:8080/hubs/submissions`, nộp bài `3901`, nhận điểm `score=8` sau 2 giây. Trang quản trị RabbitMQ tab **Connections** hiện `Grading.Worker-dtc245200039`, `Notification.Api-dtc245200039` và node `rabbit@rmq-dtc245200039`. | ![B5](anh/B5.png) |
| **B6** | Phần 3 – Bước E7 | Kiểm thử `EduSubmitCompose/requests.http`: Ca 4 trả `202` (`submissionId: 3902`), Ca 5 trả `200 OK`, `"status":"Graded"`, `"score":8`, `"studentId":"dtc245200039"`. | ![B6](anh/B6.png) |
| **B7** | Phần 5 – BT3 + BT4 (cộng điểm) | **BT4**: Đưa `Analytics.Worker` vào `compose.yaml` (5 container), tự nhận `submission.received` + `submission.graded`, in `Thong ke: da nhan 1 bai, da cham 1 bai`; tab **Exchanges → `edusubmit.submission.events` → Bindings** có đủ 2 binding của `edusubmit.analytics.submission-events`. **BT3**: Dừng RabbitMQ → `Submission.Api` trả `503` và đổi trạng thái bài `3902` thành `"Failed"`. | ![B7](anh/B7.png) |

---

## 2. Bảng kiểm thử `requests.http`

### 2.1. `OpsDemo/requests.http` (18 ca)

| Ca | Yêu cầu | Mong đợi | Kết quả thực tế | Đánh giá |
|---|---|---|---|---|
| 1 | `GET {{web}}/health` | `200 Healthy` | `200 OK` – `Healthy` (kể cả khi `backendworker` tắt) | ĐẠT |
| 2 | `GET {{web}}/health/ready` | `200 Healthy` / `503 Unhealthy` | `200 Healthy` khi Backend bật; `503 Unhealthy` khi dừng `backendworker` | ĐẠT |
| 3 | `GET {{web}}/api/config` | `200`, `runMode` theo lớp cấu hình | `200 OK` – `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"` | ĐẠT |
| 4 | `GET {{web}}/api/status` | `200`, `elapsedMs` nhỏ | `200 OK` – `webapi: "c0d3d8f3afe9"`, `backend: "3bd1a899fc33"`, `elapsedMs: 87` | ĐẠT |
| 5–6 | `fail x 2` → `GET /api/status` | `200` sau 2 lần retry | `200 OK`, `elapsedMs: 1872`, log `Thu lai lan 1 (1306 ms), lan 2 (219 ms)` | ĐẠT |
| 7–8 | `slow 3000ms x 1` → `GET /api/status` | `200` sau ~3s, lý do `TimeoutRejectedException` | `200 OK`, `elapsedMs: 2796`, log `Thu lai lan 1 sau 717 ms. Ly do: TimeoutRejectedException` | ĐẠT |
| 9–10 | `fail x 10` → `GET /api/status` | `503` sau tối đa 4 lần thử | `503` – `"Da thu toi da 4 lan trong 3132 ms. Loi cuoi: HttpRequestException"` | ĐẠT |
| 11 | `DELETE {{be}}/admin/fault` | `204 No Content` | `204 No Content` | ĐẠT |
| 12–13 | `lose-reply x 1` → `POST /api/jobs` (không khóa) | Phá thử PT1a | `201 Created`, `jobId: 3902`, `taskNo: 3` (tạo trùng **2 task**: `#2` và `#3`) | ĐẠT (PT1a) |
| 14–15 | `lose-reply x 1` → `POST /api/jobs` (có `Idempotency-Key`) | Phá thử PT1b | `200 OK`, `jobId: 3903`, `taskNo: 4`, `"replay":true` (chỉ có **1 task**) | ĐẠT (PT1b) |
| 16 | `GET {{be}}/api/tasks` | `200`, danh sách task | `200 OK`, `count: 4`, thấy rõ `3901 (done:true)`, `3902 (x2)`, `3903 (x1)` | ĐẠT |
| 17 | `POST {{web}}/api/jobs` (JSON hỏng) | `400 Bad Request` | `400 Bad Request` | ĐẠT |
| 18 | `POST {{web}}/api/jobs` (bình thường) | `201 Created`, `jobId: 3901` | `201 Created`, `jobId: 3901`, `taskNo: 1`, sau ~5s nền đánh dấu `"done":true` | ĐẠT |

### 2.2. `EduSubmitCompose/requests.http` (9 ca)

| Ca | Yêu cầu | Mong đợi | Kết quả thực tế | Đánh giá |
|---|---|---|---|---|
| 1 | `GET {{api}}/health` | `200 Healthy` | `200 OK` – `Healthy` | ĐẠT |
| 2 | `GET {{noti}}/health` | `200 Healthy` | `200 OK` – `Healthy` | ĐẠT |
| 3 | `GET {{noti}}/` | `200`, `machine` là mã container | `200 OK` – `{"service":"Notification.Api","student":"dtc245200039","machine":"5bc84ac8e4c9","status":"running"}` | ĐẠT |
| 4 | `POST {{api}}/api/submissions` | `202 Processing` | `202 Accepted` – `{"submissionId":3902,"status":"Processing","statusUrl":"/api/submissions/3902"}` | ĐẠT |
| 5 | `GET {{noti}}/api/submissions/3902/notifications` | `200 Graded + score` | `200 OK` – `{"submissionId":3902,"studentId":"dtc245200039","score":8,"status":"Graded",...}` | ĐẠT |
| 6 | `GET {{api}}/api/submissions/3902` | `200 Processing` | `200 OK` – `{"submissionId":3902,"status":"Processing"}` (đúng thiết kế Bài 7) | ĐẠT |
| 7 | `GET {{api}}/api/submissions/99999` | `404 Not Found` | `404 Not Found` | ĐẠT |
| 8 | `POST {{api}}/api/submissions` (JSON hỏng) | `400 Bad Request` | `400 Bad Request` | ĐẠT |
| 9 | `POST {{api}}/api/submissions` (khi RabbitMQ tắt) | Phá thử PT3a | `500 Internal Server Error` (trước BT3) → nâng cấp thành `503 Service Unavailable` + `Failed` (BT3) | ĐẠT (PT3a/BT3) |

---

## 3. Bảng 4 ca phá thử (`PT1` – `PT4`)

| Ca | Thao tác | Dự đoán (trước khi chạy) | Kết quả thực tế | Giải thích vì sao | Ảnh |
|---|---|---|---|---|---|
| **PT1a** | `OpsDemo`: Ca 12 (`lose-reply x 1`) → Ca 13 (`POST /api/jobs` **không** có `Idempotency-Key`) → Ca 16 (`GET /api/tasks`). | Backend xử lý xong lần 1 rồi trả 500; WebApi tự động retry POST lần 2 nên Backend sẽ tạo **2 task trùng nhau** cho cùng 1 `jobId`. | Ca 13 trả `201 Created`, `jobId: 3902`, `elapsedMs: 1066`, `taskNo: 3`, `replay: false`. Log `webapi-1` ghi `Thu lai lan 1 sau 1026 ms. Ly do: HTTP 500`. Ca 16 (`count: 3`) có **2 task cùng `jobId: 3902`**: `taskNo: 2` và `taskNo: 3`. | Đây là **lỗi bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi phân tán: máy chủ đã xử lý xong nhưng phản hồi bị mất trên đường về (giả lập bằng HTTP 500). Vì `StandardResilienceHandler` mặc định **retry mọi phương thức kể cả POST**, WebApi không biết Backend đã xử lý hay chưa nên gửi lại. Không có `Idempotency-Key`, phép tạo task không **lũy đẳng** → sinh bản ghi trùng lặp. | ![PT1a](anh/PT1a.png) |
| **PT1b** | `OpsDemo`: Ca 14 (`lose-reply x 1`) → Ca 15 (`POST /api/jobs` **có** `Idempotency-Key: dtc245200039-bai-01`) → Ca 16. | WebApi vẫn retry khi gặp 500, nhưng Backend nhận ra `Idempotency-Key` đã tồn tại nên **không tạo task mới** mà trả lại kết quả cũ (`replay: true`). | Ca 15 trả `200 OK`, `jobId: 3903`, `elapsedMs: 721`, `taskNo: 4`, `"replay": true`. Log `webapi-1` ghi `Thu lai lan 1 sau 706 ms. Ly do: HTTP 500`; `backendworker-1` ghi `task #4 (TRUNG KHOA - tra lai ket qua cu)`. Ca 16 (`count: 4`) chỉ có **đúng 1 task** cho `jobId: 3903`. | Nhờ header `Idempotency-Key` do client gửi và WebApi chuyển tiếp, `TaskStore.Add` tra bảng `_byKey`: lần retry gặp khóa cũ liền trả kết quả đã lưu (`200 OK`, `replay: true`). Phép `POST` trở nên **lũy đẳng (idempotent)**, an toàn khi retry mà không tạo dữ liệu trùng. | ![PT1b](anh/PT1b.png) |
| **PT2** | `EduSubmitCompose`: `docker compose stop grading-worker`, chạy `docker compose run --rm --no-deps realtime-client`, gửi Ca 4 thêm 2 lần (`PT2a`); sau đó `docker compose start grading-worker` và xem log (`PT2b`). | `Submission.Api`, `Notification.Api`, `RabbitMQ` vẫn chạy; máy khách chờ quá 15 giây sẽ timeout; 3 bài nằm yên trong hàng đợi `edusubmit.grading.jobs` (`Ready: 3, Consumers: 0`); bật lại worker sẽ chấm đủ cả 3 theo thứ tự. | `PT2a`: `realtime-client` nộp `3903` rồi báo `Qua thoi gian cho thong bao SubmissionGraded.`; Ca 4 nhận `202` cho `3904` và `3905`. Tab **Queues** hiện `edusubmit.grading.jobs`: `Features: D`, `Consumers: 0`, `Ready: 3`, `Total: 3`. `PT2b`: bật lại `grading-worker`, worker chấm lần lượt `3903 (02:41:49, score=8)` → `3904 (02:41:51, score=6)` → `3905 (02:41:53, score=6)`. | Đây là minh chứng **lỗi một phần (partial failure)**: chỉ `grading-worker` dừng, còn `Submission.Api` vẫn tiếp nhận bài (`202 Accepted`) và `Notification.Api` vẫn chạy. Bài nộp **không mất** vì hàng đợi `edusubmit.grading.jobs` khai báo **bền (`durable: true`)** và tin nhắn có `Persistent = true`, giữ lại theo đúng thứ tự FIFO để worker chấm bù ngay khi sống lại. Phải dùng `--no-deps` vì `realtime-client` có `depends_on: grading-worker` (thiếu nó Compose sẽ tự bật lại worker). | ![PT2a](anh/PT2a.png)<br>![PT2b](anh/PT2b.png) |
| **PT3** | `EduSubmitCompose`: `docker compose stop rabbitmq`, gửi Ca 9 (`POST /api/submissions`) và Ca 1 (`GET /health`), xem `docker compose ps -a` (`PT3a`); bật lại RabbitMQ, chờ ~28s, chạy `realtime-client` và kiểm tra Ca 6 cho bài cũ (`PT3b`). | RabbitMQ là phụ thuộc chung nên nộp bài sẽ lỗi (500), nhưng `/health` của API vẫn `200 Healthy`; khi bật lại RabbitMQ, bài mới chạy lại được còn bài cũ lúc RabbitMQ tắt bị kẹt ở `Processing`. | `PT3a`: Ca 9 trả **`500 Internal Server Error`**; Ca 1 vẫn **`200 Healthy`**; `ps -a` cho thấy `rabbitmq-1 Exited (0)` còn 2 API vẫn `Up (healthy)`. `PT3b`: sau khi start lại `rabbitmq`, `grading-worker` và `notification-api` tự kết nối lại; `realtime-client` nộp `3907` và nhận `score=8` sau 2s. Riêng bài `3906` (nộp ở PT3a) gọi Ca 6 vẫn trả `{"submissionId":3906,"status":"Processing"}`. | RabbitMQ là **phụ thuộc chung** của cả hệ thống. `/health` là **liveness probe** (chỉ hỏi "tiến trình còn sống không?"), không kiểm tra kết nối RabbitMQ nên vẫn trả `200 Healthy`. `RabbitMQ.Client` hỗ trợ tự khôi phục kết nối nên các dịch vụ tự hoạt động lại cho bài mới (`3907`). Tuy nhiên bài `3906` đã lưu `Processing` vào bộ nhớ trước khi `PublishAsync` ném lỗi nên **bị kẹt vĩnh viễn** (được khắc phục ở **BT3** bằng cách bắt lỗi → đổi trạng thái `Failed` + trả `503`). | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **PT4** | `EduSubmitCompose`: sửa tạm `compose.yaml` khối `grading-worker` thành `RabbitMq__HostName: localhost`, chạy `docker compose up -d`, chờ 5s, xem `ps -a` và `logs grading-worker`. *(Sau đó sửa lại `rabbitmq`).* | `grading-worker` không tìm thấy RabbitMQ trên `localhost:5672` nên văng lỗi kết nối và thoát ngay (`Exited`). | `edusubmit-dtc245200039-grading-worker-1` thoát với **`Exited (139)`**. Log ghi rõ: `System.Net.Sockets.SocketException (111): Connection refused` tại `CreateConnectionAsync` (`Program.cs:line 20`). Đã sửa lại `RabbitMq__HostName: rabbitmq` ngay sau khi chụp ảnh. | Trong Docker, mỗi container có network namespace riêng nên **`localhost` chính là bản thân container `grading-worker`** (nơi không có dịch vụ nào nghe cổng 5672). Ở Bài 7 chạy `dotnet run` trực tiếp trên máy thật Windows, RabbitMQ map cổng `5672:5672` ra máy thật nên `localhost:5672` gọi được. Trong Docker Compose phải dùng **tên service (`rabbitmq`)** để DNS nội bộ của mạng Compose phân giải sang IP của container `edusubmit-dtc245200039-rabbitmq-1`. | ![PT4](anh/PT4.png) |

---

## 4. Giải thích 8 kỹ thuật vận hành trọng tâm (Phần 2 & Phần 3)

1. **Cấu hình phân lớp (Bước O4):** .NET nạp cấu hình theo thứ tự `appsettings.json` → `appsettings.{Env}.json` → biến môi trường → đối số dòng lệnh (`AddEnvironmentVariables("DEMO_")` rồi nạp lại `AddCommandLine(args)` để dòng lệnh vẫn ưu tiên cao nhất). Nhờ vậy cùng một mã nguồn chạy tay (`localhost:5100`) và chạy trong Docker (`http://backendworker:8080`, `DEMO_RunMode=docker-compose`) mà **không sửa dòng code nào**.
2. **Health check Liveness vs Readiness (Bước O5):**
   - `/health` (`Predicate = _ => false`): chỉ hỏi "tiến trình còn sống không?" — dùng cho `HEALTHCHECK` của Docker.
   - `/health/ready` (`tags: ["ready"]`): kiểm tra thêm phụ thuộc (gọi `/health` của `BackendWorker` bằng `HttpClient` riêng `BackendNoRetry` không retry). Khi Backend tắt, `/health` vẫn `200 Healthy` còn `/health/ready` trả `503 Unhealthy`.
   - Do image `mcr.microsoft.com/dotnet/aspnet:10.0` không có `curl`, cả 4 Web API trong Bài 8 dùng chế độ tự khám `if (args.Contains("--health"))` gọi `http://localhost:8080/health` rồi thoát mã `0` (khỏe) hoặc `1` (ốm).
3. **Dockerfile hai giai đoạn (Bước O7 & E3):** Giai đoạn 1 (`sdk:10.0`, ~1,3 GB) chỉ để `restore` và `publish`; copy `.csproj` và project dùng chung (`Shared` / `EduSubmit.Contracts`) trước để tận dụng **layer cache**. Giai đoạn 2 chỉ lấy thư mục publish sang `aspnet:10.0` (~342 MB cho API) hoặc `runtime:10.0` (~301 MB cho console worker/client), giúp image nhẹ hơn ~4 lần và không mang mã nguồn hay SDK lên môi trường chạy.
4. **Docker Compose & `depends_on: condition: service_healthy` (Bước O8 & E4):** Đảm bảo dịch vụ phụ thuộc (`webapi`, `submission-api`, `notification-api`, `grading-worker`) chỉ khởi động sau khi `backendworker` / `rabbitmq` thực sự khỏe (`check_port_connectivity` xác nhận cổng `5672` đã mở, thay vì `ping` báo sớm gây lỗi kết nối). `grading-worker` và `analytics-worker` không khai báo `ports` vì không ai gọi HTTP tới chúng.
5. **Timeout + Retry đúng cách (Bước O9):** Dùng `AddStandardResilienceHandler` với `AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3` (tổng tối đa 4 lần), `Exponential` backoff (`~1s, ~2s, ~4s`) + `UseJitter = true` (tránh hiệu ứng bão retry đồng loạt). **Không** đặt `client.Timeout = 5s` vì nó bao trùm cả chuỗi retry và sẽ cắt ngang các lần thử lại.
6. **Idempotency-Key & Lũy đẳng (Bước O10 & PT1):** Ngăn tạo dữ liệu trùng khi xảy ra lỗi `send-omission` (`lose-reply`) khiến client/gateway retry yêu cầu `POST`.
7. **Dừng êm (`SIGTERM`) vs Giết ngay (`SIGKILL`) (Bước O11):**
   - `docker compose stop` gửi **`SIGTERM`**, .NET gọi `DemoWorkerService.StopAsync`, xử lý nốt 3 task còn lại, in `[dtc245200039] Worker dang dung (SIGTERM)... xu ly not 3 task, da xu ly 4 task. Tam biet!` rồi thoát với **mã `0`**.
   - `docker compose kill` gửi **`SIGKILL`**, tiến trình chết lập tức không kịp dọn dẹp, thoát với **mã `137`** (`128 + 9`).
8. **Quan sát hệ thống (Observability):** Structured logging (`{Tag}`, `{Calls}`, `{ElapsedMs}`, `{PID}`, `{Machine}`), `docker compose ps -a`, `docker compose logs -f`, `docker stats`, `docker images` (`opsdemo-dtc245200039-webapi` ~343 MB vs SDK 1,3 GB).

---

## 5. Bài tập mở rộng cộng điểm (Phần 5 – BT3 & BT4, ảnh `B7.png`)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
1. **`Grading.Worker/Program.cs`**: Bọc `factory.CreateConnectionAsync()` trong vòng lặp thử lại tăng dần **`1s, 2s, 4s, 8s` + jitter ngẫu nhiên (`100–450 ms`)** kèm log `[dtc245200039] [BT3]`.
2. **`EduSubmitCompose/compose.yaml`**: Bổ sung `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker`, `analytics-worker` để Docker tự khởi động lại nếu tiến trình thoát vì lỗi.
3. **`Submission.Api/Program.cs`**: Bổ sung `SubmissionStore.MarkFailed(submissionId)` và bọc `PublishAsync` / `PublishReceivedEventAsync` trong `try/catch`. Khi RabbitMQ tắt, API không còn trả `500` và để kẹt `Processing` như PT3a nữa mà chuyển trạng thái bài nộp sang **`"Failed"`** và trả **`503 Service Unavailable`** kèm lý do rõ ràng (`BrokerUnreachableException`).

### BT4 – Thêm dịch vụ mới (`Analytics.Worker`) vào Docker Compose
- Tạo `EduSubmitCompose/docker/Analytics.Worker.Dockerfile` (dùng `runtime:10.0`) và khai báo service `analytics-worker` trong `compose.yaml` **mà không sửa logic nghiệp vụ của `Grading.Worker`**.
- Kiểm thử thực tế: `docker compose ps` hiện 5 container; khi nộp bài `3901`, `analytics-worker` tự nhận cả `submission.received` và `submission.graded` và in `Thong ke: da nhan 1 bai, da cham 1 bai`. Trang quản trị RabbitMQ tab **Exchanges → `edusubmit.submission.events` → Bindings** hiển thị đầy đủ 2 binding của `edusubmit.analytics.submission-events` (ảnh **B7**).

---

## 6. Lịch sử Git commit (`≥ 8 commit` theo Phụ lục 2)
Repo được chia thành **20 commit** rõ ràng theo từng bước trong tài liệu, không đưa `bin/`/`obj/` và **có đưa tệp `.env`** (chứa MSSV `dtc245200039`):
```text
Bai8 - O1: tao solution OpsDemo, MSSV dung chung
Bai8 - O3: WebApi goi Backend (B1)
Bai8 - O4: cau hinh phan lop
Bai8 - O5: health check
Bai8 - O6: Backend day du, cong tac loi
Bai8 - O7: Dockerfile hai giai doan
Bai8 - O8: compose.yaml, chay 2 container (B2)
Bai8 - O9: timeout + retry (B3)
Bai8 - O10: POST /api/jobs, Idempotency-Key, requests.http 18 ca
Bai8 - O11 & PT1: dung em, quan sat va anh pha thu PT1a, PT1b
Bai8 - E1: chep code Bai 7
Bai8 - E2: them /health cho 2 API
Bai8 - E3: 4 Dockerfile
Bai8 - E4: compose.yaml EduSubmit
Bai8 - E5: chay EduSubmit bang compose (B4)
Bai8 - E6: may khach trong container (B5)
Bai8 - E7: requests.http EduSubmit (B6)
Bai8 - PT: anh pha thu PT2-PT4
Bai8 - BT3-BT4: chiu loi RabbitMQ 503/Failed + Analytics.Worker (B7)
Bai8 - README: bao cao chi tiet, bang kiem thu va giai thich day du
```
