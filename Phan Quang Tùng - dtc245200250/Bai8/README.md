# Bài 8: Vận hành hệ thống phân tán — Docker Compose, quan sát và xử lý lỗi
- Họ và tên: Phan Quang Tùng
- MSSV: DTC245200250
- Lớp: CNTT K23E

## Giải thích

### Câu 1: Cấu hình phân lớp theo thứ tự ưu tiên và cơ chế định địa chỉ bằng tên service trong Docker Compose (thay vì `localhost`)
- **Cấu hình phân lớp (Layered Configuration) và thứ tự ưu tiên trong .NET:**
  - Mặc định `WebApplication.CreateBuilder(args)` nạp cấu hình từ thấp đến cao: `appsettings.json` → `appsettings.{Environment}.json` → biến môi trường → đối số dòng lệnh (`args`). Nguyên tắc cốt lõi là **nguồn nạp sau ghi đè nguồn nạp trước** khi cùng tên khóa.
  - Trong `OpsDemo/src/WebApi/Program.cs`, ta gọi thêm `AddEnvironmentVariables("DEMO_")` để đọc các biến môi trường có tiền tố `DEMO_` (bỏ tiền tố: `DEMO_RunMode=bien-moi-truong` → khóa `RunMode`, `DEMO_Logging__LogLevel__Default=Information` → `Logging:LogLevel:Default`). Vì nguồn thêm sau cùng sẽ thắng, nếu dừng ở đây thì biến `DEMO_` sẽ ghi đè cả đối số dòng lệnh; do đó bắt buộc gọi tiếp `builder.Configuration.AddCommandLine(args)` để **đối số dòng lệnh luôn giữ mức ưu tiên cao nhất** (`appsettings.json` < `DEMO_RunMode` < `--RunMode=dong-lenh`).
  - **Lợi ích trong vận hành:** Không viết cứng (hardcode) địa chỉ dịch vụ trong mã nguồn. Cùng một mã nguồn `WebApi` và `EduSubmit`, khi chạy tay trên máy thật đọc `http://localhost:5100` / `localhost` từ `appsettings.json`, còn khi đưa vào Docker Compose chỉ cần truyền biến môi trường `BackendUrl=http://backendworker:8080`, `RabbitMq__HostName=rabbitmq` (dấu `__` tương đương dấu `:` trong khóa cấu hình phân cấp; chú ý Linux phân biệt hoa thường nên `RabbitMq__HostName` phải khớp chính xác) mà **không cần sửa code hay biên dịch lại**.
- **Vì sao không dùng `localhost` trong container mà phải dùng tên service và cổng nội bộ:**
  - Khi chạy tay ở Bước O3 (`B1.png`), `WebApi` và `BackendWorker` là 2 tiến trình trên cùng một hệ điều hành Windows (`webapi: "AMBROSE"`, `backend: "AMBROSE"`), chia sẻ chung loopback `localhost` nên `WebApi` gọi được `http://localhost:5100`.
  - Khi chạy trong Docker Compose (`B2.png`, `B6.png`), mỗi container có network namespace riêng biệt giống như một máy độc lập (`Environment.MachineName` đổi thành mã container 12 ký tự như `c1afaf877b01`, `851e3595d294`, `e27570106005`; `processId = 1`). Bên trong container `webapi` hay `grading-worker`, `localhost` chỉ chính container đó — không có `BackendWorker` hay `RabbitMQ` nào nghe trên đó (minh chứng ở `PT4.png`: đặt `RabbitMq__HostName: localhost` khiến `grading-worker` lập tức lỗi `BrokerUnreachableException`).
  - Docker Compose tự tạo một mạng nội bộ (bridge network) kèm DNS nội bộ ánh xạ **tên service** (`backendworker`, `rabbitmq`, `submission-api`, `notification-api`) sang IP nội bộ của container tương ứng. Các dịch vụ gọi nhau qua **tên service + cổng bên trong container** (`http://backendworker:8080`, `http://submission-api:8080`, `http://notification-api:8080`, `rabbitmq:5672`).
- **Phân biệt cổng ngoài (`ports`) và cổng trong (`ASPNETCORE_HTTP_PORTS=8080`):**
  - Khai báo `ports: "5000:8080"` (`5200:8080`, `5300:8080`) chỉ mở cửa ánh xạ từ máy thật (host) vào cổng `8080` bên trong container để người dùng hoặc `requests.http` gọi từ bên ngoài (`http://localhost:5200`).
  - Giao tiếp giữa các container bên trong mạng Compose luôn đi trực tiếp tới cổng nội bộ `8080` (ví dụ `realtime-client` nhận đối số `http://submission-api:8080` và `http://notification-api:8080`).
  - `grading-worker` và `analytics-worker` **không khai báo `ports`** vì không có dịch vụ nào gọi HTTP vào chúng; chúng chỉ chủ động mở kết nối AMQP đi ra tới `rabbitmq:5672`. (Trong `OpsDemo`, `backendworker` mở `5100:8080` chỉ phục vụ học tập để gửi `/admin/fault` từ máy thật; hệ thống sản xuất sẽ không mở cổng này ra ngoài).
  - Tệp `.env` chứa `MSSV=dtc245200250` kết hợp `name: opsdemo-${MSSV}`, `name: edusubmit-${MSSV}` và `hostname: rmq-${MSSV}` giúp tách biệt tên container/mạng theo từng sinh viên và hiển thị rõ `rabbit@rmq-dtc245200250` trên RabbitMQ Management.

### Câu 2: Health check (`/health` vs `/health/ready`), `depends_on: service_healthy` và kiểm tra cổng RabbitMQ
- **Phân biệt hai loại kiểm tra sức khỏe:**
  - **`/health` (Liveness — "tiến trình còn sống không?"):** Cấu hình `Predicate = _ => false` nên không chạy các phép kiểm tra phụ thuộc, chỉ cần ứng dụng web còn phản hồi HTTP `200 Healthy`. Docker `HEALTHCHECK` dùng đường dẫn này để đánh dấu `(healthy)` trên `docker compose ps`. Khi `BackendWorker` hoặc `RabbitMQ` tắt, `/health` của `WebApi` và `Submission.Api` **vẫn trả `200 Healthy`** (`PT3a.png`) vì bản thân tiến trình web vẫn sống — tránh việc bộ điều phối khởi động lại vòng lặp vô ích khi lỗi nằm ở dịch vụ khác.
  - **`/health/ready` (Readiness — "có sẵn sàng phục vụ yêu cầu không?"):** Cấu hình `Predicate = c => c.Tags.Contains("ready")`, chạy `BackendReachableCheck` để gọi `GET /health` của `BackendWorker`. Khi Backend tắt, `/health` vẫn `200 Healthy` nhưng `/health/ready` lập tức trả **`503 Unhealthy`**, báo cho load balancer ngừng định tuyến lưu lượng sang instance này.
  - **Vì sao `BackendReachableCheck` phải dùng `HttpClient` riêng `BackendNoRetry`:** `HttpClient` chính `"Backend"` đã gắn chính sách retry nhiều lần (mất 4–8 giây). Health check cần trả lời nhanh trong 1 lần thử (`Timeout = 2s`, không retry) để không kéo dài thời gian phát hiện lỗi và không làm tắc chuỗi kiểm tra định kỳ.
- **Cơ chế tự khám `--health` thay cho `curl`:**
  - Image runtime `mcr.microsoft.com/dotnet/aspnet:10.0` được tối giản nên **không cài sẵn `curl`**. Thay vì cài thêm công cụ ngoài làm phình image, ứng dụng thêm nhánh `if (args.Contains("--health"))` ở đầu `Program.cs`: khi Docker chạy `CMD ["dotnet", "WebApi.dll", "--health"]`, tiến trình con tự gửi `GET http://localhost:8080/health` và thoát với mã `0` (khỏe) hoặc `1` (ốm). Vì đầu tệp đã có lệnh `return 0/1`, cuối tệp bắt buộc có `return 0;` sau `app.Run();` để tránh lỗi biên dịch `CS0161`.
- **Thứ tự khởi động `depends_on` với `condition: service_healthy` và `check_port_connectivity`:**
  - Dạng ngắn `depends_on: [rabbitmq]` chỉ đảm bảo container RabbitMQ đã ở trạng thái `Started`, nhưng tiến trình Erlang/RabbitMQ bên trong cần ~12–20 giây mới mở cổng AMQP `5672`. Nếu dịch vụ .NET khởi chạy ngay sẽ gặp lỗi kết nối và thoát.
  - Dùng `condition: service_healthy` buộc Compose chờ container phụ thuộc chuyển sang `(healthy)` (`Waiting` → `Healthy` → `Started`).
  - Với RabbitMQ, ta dùng `rabbitmq-diagnostics -q check_port_connectivity` thay vì `ping` (chỉ kiểm tra tiến trình còn sống, có thể báo khỏe sớm vài giây trước khi cổng `5672` thực sự mở), đảm bảo khi `rabbitmq` báo `(healthy)` thì cổng `5672` đã sẵn sàng nhận kết nối thật từ `Submission.Api`, `Notification.Api`, `Grading.Worker` và `Analytics.Worker`.

### Câu 3: Các dạng lỗi phân tán, Timeout + Retry đúng cách với `AddStandardResilienceHandler`
- **Phân loại các lỗi được mô phỏng bằng công tắc lỗi `/admin/fault`:**
  - **`fail` (trả `503 Service Unavailable` trước khi xử lý):** Mô phỏng lỗi máy chủ quá tải hoặc bỏ sót khi nhận (receive-omission) — công việc chưa được thực hiện, có thể thử lại an toàn.
  - **`slow` (trì hoãn `3000 ms` > `AttemptTimeout 2s`):** Mô phỏng **lỗi thời gian (timing failure)** — dịch vụ không chết nhưng trả lời quá muộn so với ngưỡng cho phép, sinh ra `Polly.Timeout.TimeoutRejectedException`.
  - **`lose-reply` (xử lý xong rồi mới trả `500`):** Mô phỏng **lỗi bỏ sót khi gửi (send-omission)** — tác vụ đã ghi nhận ở Backend nhưng phản hồi bị mất trên đường truyền về, khiến bên gọi không biết việc đã thành công hay chưa.
- **Vì sao PHẢI bỏ `client.Timeout = 5s` khi dùng `AddStandardResilienceHandler`:**
  - `HttpClient.Timeout` là đồng hồ tổng bao trùm **toàn bộ** chuỗi các lần thử lại. Với lịch backoff `~1s + ~2s + ~4s` (chưa tính thời gian từng lần thử), `client.Timeout = 5s` sẽ cắt ngang chuỗi retry giữa chừng trước khi hết số lần thử.
  - Giải pháp đúng là tách làm hai đồng hồ rõ ràng:
    1. **`AttemptTimeout = 2s`:** Giới hạn chờ cho **từng lần thử đơn lẻ** (quá 2s coi lần thử đó thất bại bằng `TimeoutRejectedException` để chuyển sang lần thử tiếp theo).
    2. **`TotalRequestTimeout = 15s`:** Giới hạn trần cho **cả chuỗi thử** (1 lần gọi đầu + `MaxRetryAttempts = 3` lần thử lại = tối đa 4 lần gọi) để yêu cầu không treo vô hạn.
- **Ý nghĩa của Exponential Backoff + Jitter (`UseJitter = true`):**
  - **Exponential Backoff (`Delay = 1s`):** Khoảng nghỉ giữa các lần thử tăng theo lũy thừa (~1s, ~2s, ~4s) giúp giảm áp lực lên dịch vụ đang gặp sự cố để nó có thời gian hồi phục.
  - **Jitter (nhiễu ngẫu nhiên):** Cộng/trừ một khoảng ngẫu nhiên vào thời gian chờ (thực tế trên `B3.png`: lần 1 chờ `875 ms`, lần 2 chờ `1826 ms`, không tròn chẵn `1000 ms`/`2000 ms`). Jitter ngăn hiệu ứng "bầy đàn" (**thundering herd**) khi hàng nghìn client đồng loạt retry vào cùng một mili giây làm sập lại Backend vừa hồi phục.
- **Giới hạn của Retry:** Retry chỉ che được **lỗi tạm thời** (`fail x2` ở `B3.png` trả `200` sau `2795 ms`, `slow 3000ms` trả `200` sau `2354 ms`), **không cứu được lỗi kéo dài** (`fail x10` vượt quá 4 lần thử sẽ trả `503 Backend khong tra loi` sau ~4–8 giây, giải phóng tài nguyên sớm thay vì giữ kết nối mãi).

### Câu 4: Rủi ro trùng lặp khi retry `POST`, tính lũy đẳng (`Idempotency-Key`), lỗi một phần và phụ thuộc chung
- **Nguy cơ trùng dữ liệu và vai trò của `Idempotency-Key`:**
  - `GET` là thao tác chỉ đọc (tự nhiên có tính lũy đẳng), nhưng `POST /api/jobs` tạo dữ liệu mới. `StandardResilienceHandler` mặc định retry cả phương thức `POST`.
  - Khi xảy ra lỗi mất phản hồi (`lose-reply`), Backend đã tạo xong `taskNo: 1` cho `jobId: 25001` nhưng trả `500`. WebApi không biết task đã tạo nên tự động retry sau `855 ms` → Backend nhận yêu cầu lần 2 (không có khóa nhận diện) và tạo tiếp `taskNo: 2` trùng hệt `jobId: 25001` (`PT1a.png`).
  - Khi client gửi kèm header **`Idempotency-Key: dtc245200250-bai-01`**, WebApi chuyển tiếp header này sang Backend. `TaskStore` lưu ánh xạ `key → BackendTaskResult` trong `ConcurrentDictionary`: lần thử đầu tạo `taskNo: 3` rồi trả `500` giả lập; lần thử lại sau `766 ms` gửi đúng khóa đó → Backend phát hiện trùng khóa, **không tạo task mới** mà trả `200 OK` kèm kết quả cũ (`replay: true`, `PT1b.png`). Đây là cơ chế **lũy đẳng (idempotency)** bảo vệ hệ thống trước thao tác retry trên mạng không tin cậy.
- **Lỗi một phần (Partial Failure) và hàng đợi bền (Durable Queue) trong EduSubmit:**
  - Khác với ứng dụng đơn khối (sập một chỗ là chết cả hệ thống), trong EduSubmit (`PT2a.png`–`PT2b.png`) khi `grading-worker` bị dừng, `Submission.Api` vẫn tiếp nhận bài (`202 Accepted`), `Notification.Api` vẫn giữ kết nối SignalR, và các bài nộp (`25003`, `25004`, `25005`) được giữ an toàn trong hàng đợi bền `edusubmit.grading.jobs` (`durable: true`, `Persistent = true`, hiển thị cờ `D` và `Ready = 3` trên RabbitMQ). Khi `grading-worker` khởi động lại, toàn bộ 3 bài được chấm lần lượt theo đúng thứ tự FIFO mà không mất dữ liệu.
  - Phải dùng cờ `--no-deps` trong `docker compose run --rm --no-deps realtime-client` vì `realtime-client` khai báo `depends_on: [grading-worker]`; nếu thiếu `--no-deps`, Docker Compose sẽ tự động bật lại `grading-worker` và làm sai kịch bản phá thử.
- **Phụ thuộc chung (Shared Dependency) và ranh giới trách nhiệm giữa các dịch vụ:**
  - RabbitMQ là phụ thuộc chung (Single Point of Failure nếu chỉ chạy 1 node) của luồng bất đồng bộ: khi dừng `rabbitmq` (`PT3a.png`), `Submission.Api` không thể đẩy job vào hàng đợi (trả `503` và đánh dấu `status: Failed` theo BT3). Nhờ bật `AutomaticRecoveryEnabled = true`, khi `rabbitmq` chạy lại (`PT3b.png`), `Grading.Worker`, `Notification.Api` và `Analytics.Worker` tự động phục hồi kết nối mà không cần restart container.
  - Trong `B6.png`, `GET /api/submissions/25002` tại `Submission.Api` vẫn trả `"status": "Processing"` dù `Notification.Api` đã có `"status": "Graded", "score": 8`. Đây là chủ đích kiến trúc hướng sự kiện (Event-Driven) từ Bài 7: `Submission.Api` chỉ biết đẩy job vào hàng đợi, không nhận ngược kết quả chấm; sự kiện `submission.graded` phát lên topic exchange `edusubmit.submission.events` để các bên quan tâm (`Notification.Api`, `Analytics.Worker`) tự đăng ký nhận độc lập.

### Câu 5: Dockerfile nhiều giai đoạn, Structured Logging, dừng êm (`SIGTERM`) vs giết ngay (`SIGKILL`) và vận hành bằng Compose
- **Dockerfile hai giai đoạn (Multi-stage Build), Layer Cache và `.dockerignore`:**
  - **Giai đoạn 1 (`AS build`):** Dùng `mcr.microsoft.com/dotnet/sdk:10.0` (~1,3 GB) chứa đầy đủ trình biên dịch để `dotnet restore` và `dotnet publish -c Release --no-restore /p:UseAppHost=false`.
  - **Tối ưu Layer Cache:** Chép các tệp `.csproj` cùng thư mục dùng chung (`src/Shared/` ở `OpsDemo`, `src/EduSubmit.Contracts/` ở `EduSubmitCompose`) và chạy `dotnet restore` **trước** khi chép mã nguồn `.cs`. Nhờ đó mỗi khi sửa code nghiệp vụ mà không đổi gói NuGet, Docker tái sử dụng hoàn toàn lớp `restore` đã cache, rút ngắn thời gian build từ vài phút xuống chỉ vài giây.
  - **Giai đoạn 2 (Runtime):** Chỉ chép tệp đã publish (`COPY --from=build /app .`) sang `mcr.microsoft.com/dotnet/aspnet:10.0` (~342 MB cho các API web) hoặc `mcr.microsoft.com/dotnet/runtime:10.0` (~302 MB cho ứng dụng console `Grading.Worker`, `Analytics.Worker`, `Submission.RealtimeClient`). Image thành phẩm nhỏ hơn ~4 lần so với SDK, khởi chạy nhanh và giảm bề mặt tấn công vì không chứa mã nguồn `.cs` hay trình biên dịch.
  - **`.dockerignore`:** Chặn gửi `bin/`, `obj/`, `.vs/` từ Windows vào Docker build context, tránh làm nặng context và tránh xung đột tệp biên dịch Windows bên trong container Linux.
- **Log có cấu trúc (Structured Logging):**
  - Thay vì nối chuỗi thủ công (`$"Nhan lan {n}"`), mã nguồn dùng template tham số như `LogInformation("{Tag} Thu lai lan {Attempt} sau {DelayMs} ms. Ly do: {Reason}", ...)` hay `LogInformation("{Tag} Worker bat dau. PID={PID}, May={Machine}", ...)`. Mỗi `{...}` được giữ lại như cặp khóa–giá trị có cấu trúc, giúp các hệ thống gom log tập trung (Seq, ELK, OpenTelemetry) lọc, thống kê và truy vết chính xác theo `JobId`, `SubmissionId`, `ElapsedMs` hay `Machine` giữa nhiều container.
- **Dừng êm (`docker stop` / `SIGTERM`) so với giết ngay (`docker kill` / `SIGKILL`):**
  - **`docker stop`** gửi tín hiệu **`SIGTERM`** cho tiến trình PID 1 trong container và chờ tối đa `stop_grace_period: 10s`. Ứng dụng .NET (đặt `ShutdownTimeout = 8s` < `10s`) kích hoạt `DemoWorkerService.StopAsync`, cho phép dịch vụ nền xử lý nốt task còn dang dở (`ProcessPending()`), in log `[dtc245200250] Worker dang dung (SIGTERM)... xu ly not ... task. Tam biet!` rồi thoát sạch với **mã thoát `0`**.
  - **`docker kill`** gửi **`SIGKILL`**, nhân hệ điều hành chấm dứt tiến trình ngay lập tức; `StopAsync` không được chạy, dữ liệu dở dang trong bộ nhớ có thể mất và container thoát với **mã thoát `137`** (`128 + 9`).
- **Tách tác vụ chạy một lần bằng `profiles: ["client"]`:**
  - `realtime-client` là ứng dụng console chạy theo yêu cầu chứ không chạy thường trực. Gắn `profiles: ["client"]` giúp `docker compose up -d` chỉ khởi chạy các dịch vụ nền, còn khi cần kiểm thử thì dùng `docker compose --profile client build` và `docker compose run --rm realtime-client` (cờ `--rm` tự xóa container tạm sau khi chạy xong, tránh tích tụ container rác).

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
