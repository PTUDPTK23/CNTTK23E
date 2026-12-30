# Bài 8 – Vận hành hệ thống phân tán với Docker và Docker Compose

## 1. Thông tin sinh viên

- **Họ và tên:** Nguyễn Duy Trường
- **MSSV:** `dtc245200120`
- **Học phần:** Phát triển ứng dụng phân tán – TS. Dương Thu Mây
- **Nhánh Git:** `bai8-dtc245200120`
- **Thư mục bài làm:** `Nguyễn Duy Trường - dtc245200120/Bai8/`
- **Môi trường thực hiện:** Đang khởi tạo và kiểm tra (.NET SDK 10.0.403, Docker Desktop, Docker Compose).

## 2. Kiến trúc hệ thống

(Sẽ cập nhật chi tiết sơ đồ OpsDemo và EduSubmitCompose sau khi hoàn thành chạy thực tế.)

## 3. Hướng dẫn chạy

(Sẽ cập nhật đầy đủ các lệnh build, up, ps, logs, run client, stop, start, down.)

### Kiểm thử cấu hình phân lớp (OpsDemo — Bước 2)

Trong `OpsDemo/src/WebApi/Program.cs`, các nguồn cấu hình được nạp theo thứ tự **nguồn sau ghi đè nguồn trước**:

1. `appsettings.json` (thấp nhất — giá trị mặc định).
2. `appsettings.Development.json` (ghi đè khi `ASPNETCORE_ENVIRONMENT=Development`).
3. Biến môi trường có tiền tố `DEMO_` (`AddEnvironmentVariables("DEMO_")`, ví dụ `DEMO_RunMode` → khóa `RunMode`).
4. Tham số dòng lệnh (`AddCommandLine(args)`, ví dụ `--RunMode=dong-lenh` — cao nhất).

Kết quả chạy thực tế `GET http://localhost:5000/api/config`:

| Lần chạy | Nguồn ưu tiên thắng | JSON thực tế |
| --- | --- | --- |
| 1 (`Production`) | `appsettings.json` | `{"student":"dtc245200120","runMode":"appsettings.json","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":16368}` |
| 2 (`Development`) | `appsettings.Development.json` | `{"student":"dtc245200120","runMode":"appsettings.Development.json","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":14192}` |
| 3 (`DEMO_RunMode=bien-moi-truong`) | Biến môi trường `DEMO_` | `{"student":"dtc245200120","runMode":"bien-moi-truong","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":964}` |
| 4 (`DEMO_RunMode=bien-moi-truong` + `--RunMode=dong-lenh`) | Dòng lệnh `--RunMode` | `{"student":"dtc245200120","runMode":"dong-lenh","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":23572}` |

Thứ tự ưu tiên thực tế: **Dòng lệnh (`--RunMode`) > Biến môi trường (`DEMO_RunMode`) > `appsettings.Development.json` > `appsettings.json`**.

### Kiểm thử Health check hai mức (OpsDemo — Bước 5)

| Thời điểm | `GET :5000/health` (Liveness) | `GET :5000/health/ready` (Readiness) | `GET :5000/api/status` | Trạng thái `webapi` trong `docker compose ps` |
| --- | --- | --- | --- | --- |
| Bình thường | `200 Healthy` | `200 Healthy` | `200` (`elapsedMs: 26`) | `Up (healthy)` |
| Sau `docker compose stop backendworker` | `200 Healthy` | `503 Unhealthy` | `503` (`elapsedMs: 5963`, `Name or service not known (backendworker:8080)`) | `Up 23 seconds (healthy)` |

- **Liveness (`/health`, `Predicate = _ => false`)**: Chỉ hỏi "tiến trình WebApi còn sống và trả lời HTTP được không?" — không gọi sang dịch vụ phụ thuộc, để Docker không khởi động lại `webapi` một cách vô ích khi lỗi nằm ở `backendworker`.
- **Readiness (`/health/ready`, tag `"ready"`)**: Hỏi "WebApi đã sẵn sàng phục vụ nghiệp vụ (gọi được Backend) chưa?" — khi `backendworker` dừng, endpoint này trả `503 Unhealthy` dù container `webapi` vẫn hiển thị `Up (healthy)`.

### Kiểm thử Timeout và Retry (OpsDemo — Bước 6)

| Ca thử | Công tắc lỗi Backend | Kết quả `/api/status` | Log thực tế trên `webapi` |
| --- | --- | --- | --- |
| 5–6 | `fail` × 2 | `200 OK`, `elapsedMs: 1623` (`![](anh/B3.png)`) | `Thu lai lan 1 sau 1093 ms. Ly do: HTTP 503`; `Thu lai lan 2 sau 520 ms. Ly do: HTTP 503` |
| 7–8 | `slow` 3000 ms × 1 | `200 OK`, `elapsedMs: 3299` | `Thu lai lan 1 sau 1167 ms. Ly do: TimeoutRejectedException` |
| 9–10 | `fail` × 10 | `503 Service Unavailable`, `elapsedMs: 3639` | `Thu lai lan 1 sau 107 ms`; `lan 2 sau 1416 ms`; `lan 3 sau 2101 ms` (`da thu toi da 4 lan`) |

> Ghi chú về số liệu: Giá trị `DelayMs` không tròn (ví dụ `1093 ms`, `520 ms`, `1167 ms`, `107 ms`, `1416 ms`, `2101 ms`) là bằng chứng rõ ràng cho **jitter (nhiễu ngẫu nhiên)** kết hợp **exponential backoff** của `AddStandardResilienceHandler`.

### Kiểm thử Graceful Shutdown và quan sát hệ thống (OpsDemo — Bước 8)

| Thao tác | Tín hiệu | `StopAsync` chạy? | Mã thoát (`docker compose ps -a`) | Log thực tế |
| --- | --- | --- | --- | --- |
| `docker compose stop backendworker` | `SIGTERM` (chờ tối đa `stop_grace_period: 10s`) | Có | `Exited (0)` | `Application is shutting down...` → `[dtc245200120] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 3 task. Tam biet!` |
| `docker compose kill backendworker` | `SIGKILL` ngay lập tức | Không | `Exited (137)` (`128 + 9`) | Không có dòng `Tam biet!`; dừng ngay sau health check cuối |

Kết quả `docker stats --no-stream` thực tế trên `OpsDemo`:

```text
NAME                                   CPU %     MEM USAGE / LIMIT     NET I/O
opsdemo-dtc245200120-webapi-1          14.36%    34.68MiB / 7.649GiB   5.07kB / 4.89kB
opsdemo-dtc245200120-backendworker-1   0.06%     15.43MiB / 7.649GiB   872B / 126B
```

## 4. Bảng phá thử bắt buộc

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Ảnh minh chứng | Giải thích nguyên nhân |
| --- | --- | --- | --- | --- | --- |
| PT1 | OpsDemo `lose-reply`: POST không khóa (PT1a) rồi có `Idempotency-Key` (PT1b) | Khi không có `Idempotency-Key` (PT1a), Backend xử lý xong task nhưng trả 500 giả lập mất phản hồi nên WebApi retry POST và tạo thành 2 task trùng cùng một mã job (`12001`). Khi có `Idempotency-Key` (PT1b), lần retry sẽ khớp khóa cũ và trả lại kết quả cũ (`replay: true`), chỉ có 1 task được tạo cho mã job `12002`. | **Đúng dự đoán.** Trước thí nghiệm: `0` task. **PT1a** (không khóa, `job=12001`): Backend tạo `task #1`, trả `500` giả lập mất phản hồi → WebApi retry sau `1327 ms` → Backend tạo thêm `task #2` trùng `jobId: 12001` (`count: 2`). **PT1b** (khóa `dtc245200120-bai-01`, `job=12002`): Backend tạo `task #3`, trả `500` → WebApi retry sau `1130 ms` → Backend log `TRUNG KHOA - tra lai ket qua cu`, trả `replay: true`, tổng `count: 3` (không có `task #4`). | ![](anh/PT1a.png) ![](anh/PT1b.png) | **Bỏ sót khi gửi (send-omission):** server đã xử lý xong nhưng phản hồi bị mất nên client không biết kết quả. Do `POST` không mặc định lũy đẳng, retry của WebApi tạo dữ liệu trùng. `Idempotency-Key` lưu kết quả trong `ConcurrentDictionary`; khi khóa cũ lặp lại, Backend trả kết quả cũ thay vì tạo task mới. **Giới hạn:** lưu khóa trong RAM sẽ mất nếu container khởi động lại (hệ thống thật phải lưu bảng CSDL có ràng buộc `UNIQUE`). |
| PT2 | Dừng `grading-worker`, nộp 3 bài (`--no-deps`), rồi start lại | Dự đoán: API vẫn nhận bài và trả `202 Processing` dù Worker đã dừng; `realtime-client` chạy với `--no-deps` sẽ hết thời gian chờ 15 giây (không nhận được điểm). Ba bài nằm chờ trong hàng đợi bền `edusubmit.grading.jobs` (`Ready = 3`, `Consumers = 0`). Khi bật lại `grading-worker`, nó sẽ tiêu thụ và chấm đủ 3 bài theo đúng thứ tự FIFO. | **Đúng dự đoán.** `realtime-client --no-deps` nộp bài `12002` và hết giờ chờ 15 giây (`Qua thoi gian cho thong bao SubmissionGraded.`). Hai lệnh `POST` tiếp theo tạo `12003` và `12004`, đều trả `202 Processing`. Hàng đợi bền `edusubmit.grading.jobs` (`D`) tích lũy `Ready = 3`, `Unacked = 0`, `Total = 3`. Khi `docker compose start grading-worker`, worker chấm đủ 3 bài theo đúng thứ tự: `12002` (`02:28:51`), `12003` (`02:28:53`), `12004` (`02:28:55`), đều `score=8`. | ![](anh/PT2a.png) ![](anh/PT2b.png) | **Lỗi một phần:** Worker dừng nhưng API, RabbitMQ và Notification.Api vẫn hoạt động. Bắt buộc dùng `--no-deps` khi chạy `realtime-client`, nếu không Compose sẽ tự khởi động lại `grading-worker` do `depends_on`. Hàng đợi `durable: true` (`D`) kết hợp `Persistent = true` trên thông điệp giúp giữ lại 3 job khi worker vắng mặt và giao lại khi worker bật lên (lưu ý: riêng cờ `durable` của queue không bảo đảm thông điệp tồn tại qua mọi sự cố nếu thiếu `Persistent = true` và `publisher confirms`). |
| PT3 | Dừng `rabbitmq`: ca 9 và ca 1; start lại, nộp bài mới | Dự đoán: Khi `rabbitmq` dừng, `POST /api/submissions` (ca 9) ở bản cơ bản sẽ trả `HTTP 500` do không kết nối được RabbitMQ, nhưng `GET /health` (ca 1) vẫn trả `200 Healthy` vì chỉ kiểm tra tiến trình còn sống (health nông). Bài nộp lỗi sẽ bị kẹt trạng thái `Processing` trong bộ nhớ `Submission.Api`. Khi bật lại `rabbitmq`, `Grading.Worker` và `Notification.Api` tự khôi phục kết nối nhờ `RabbitMQ.Client`, bài nộp mới sẽ chấm và trả điểm qua SignalR thành công. | **Đúng dự đoán.** Khi dừng `rabbitmq`: ca 9 `POST` trả `HTTP 500` sau `4046 ms`; ca 1 `GET :5200/health` vẫn trả `200 Healthy`; cả 3 container .NET vẫn `Up` (`submission-api` và `notification-api` vẫn `healthy`). Bài lỗi `12005` kẹt mãi ở `"status":"Processing"`. Sau `docker compose start rabbitmq`, RabbitMQ đạt `healthy` sau `12.2 s` (tổng thời gian chờ tự kết nối lại `18.2 s`), hai kết nối `Notification.Api-dtc245200120` (`48808`) và `Grading.Worker-dtc245200120` (`45406`) tự nối lại, bài mới `12006` chấm và nhận `score=8` qua SignalR sau 2 giây. | ![](anh/PT3a.png) ![](anh/PT3b.png) | **Điểm phụ thuộc chung:** RabbitMQ dừng làm toàn bộ luồng nộp–chấm–báo ngừng dù 3 tiến trình .NET vẫn `Up`. `/health` là liveness nông (chỉ kiểm tra tiến trình sống) nên không phản ánh khả năng làm nghiệp vụ — *"healthy không đồng nghĩa làm được việc"*. Trong bản cơ bản, `Submission.Api` ghi `Processing` trước khi publish và không bắt ngoại lệ nên bài `12005` bị kẹt `Processing` mãi mãi. `RabbitMQ.Client` bật sẵn cơ chế tự khôi phục kết nối (`AutorecoveringConnection`) nên hai worker tự nối lại sau khi broker hồi phục. |
| PT4 | `RabbitMq__HostName: localhost` cho `grading-worker` | Dự đoán: Trong container `grading-worker`, `localhost` trỏ tới loopback `127.0.0.1` của chính container đó (không có RabbitMQ đang chạy trong container này). Do lỗi xảy ra ngay lần kết nối đầu tiên lúc khởi động và không có cơ chế retry/try-catch, `grading-worker` sẽ ném `BrokerUnreachableException` (`Connection refused` tới `127.0.0.1:5672`) và thoát với trạng thái `Exited`. | **Đúng dự đoán.** `edusubmit-dtc245200120-grading-worker-1` thoát với **`Exited (139)`**. Log ghi: `BrokerUnreachableException: None of the specified endpoints were reachable` → `ConnectFailureException: Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, cả 4 container chạy lại bình thường (3 healthy). | ![](anh/PT4.png) | Mỗi container có namespace mạng riêng nên `localhost` bên trong `grading-worker` là chính nó, còn RabbitMQ chạy ở container khác. Docker Compose cung cấp DNS nội bộ phân giải tên service `rabbitmq` sang IP container broker. Khác với PT3 (mất kết nối lúc **đang chạy** → thư viện tự khôi phục), PT4 lỗi ngay lần kết nối **đầu tiên** nên ngoại lệ không được bắt làm tiến trình sập và container `Exited (139)`. |
