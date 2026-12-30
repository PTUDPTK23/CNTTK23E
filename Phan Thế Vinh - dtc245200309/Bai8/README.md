# Bài 8 - Vận hành hệ thống phân tán với Docker Compose

- Họ tên: Phan Thế Vinh
- MSSV: `dtc245200309`
- Lớp: CNTTK23E
- Nhánh: `bai8-dtc245200309`

## 1. Cấu trúc thư mục

- `OpsDemo/`: demo 2 dịch vụ `WebApi` và `BackendWorker`, kèm cấu hình phân lớp, health check, Dockerfile hai giai đoạn, `compose.yaml`, `.env`, timeout + retry, `Idempotency-Key` và `requests.http` (18 ca).
- `EduSubmitCompose/`: hệ thống EduSubmit chạy bằng Docker Compose gồm `rabbitmq`, `submission-api`, `notification-api`, `grading-worker` và `realtime-client` (profile `client`), kèm 4 Dockerfile, `compose.yaml`, `.env` và `requests.http`.
- `anh/`: ảnh minh chứng `B1.png` đến `B6.png` và ảnh phá thử `PT1a.png`, `PT1b.png`, `PT2a.png`, `PT2b.png`, `PT3a.png`, `PT3b.png`, `PT4.png`.

## 2. Quá trình làm và kiểm thử

### Phần 2 - OpsDemo (O1-O11)
- O1-O3: Tạo solution `OpsDemo` gồm `WebApi` (cổng `5000`), `BackendWorker` (cổng `5100`) và `src/Shared/StudentInfo.cs` (`dtc245200309`, `IdBase = 30900`), build 0 lỗi. Chạy tay 2 tiến trình, `GET /api/status` trả `200`, dừng Backend trả `503`.
- O4: Cấu hình phân lớp `AddEnvironmentVariables("DEMO_")` và nạp lại `AddCommandLine(args)`. Test 3 lần chạy ra đúng thứ tự `appsettings.json`, `bien-moi-truong`, `dong-lenh`.
- O5: Thêm `/health`, `/health/ready` và chế độ tự khám `--health`. Khi tắt Backend, `/health` vẫn trả `200 Healthy` còn `/health/ready` trả `503 Unhealthy`.
- O6: Hoàn thiện `BackendWorker` với công tắc lỗi `/admin/fault` (`fail`, `slow`, `lose-reply`), `POST /api/tasks` hỗ trợ `Idempotency-Key`, `DemoWorkerService` và `StopAsync` dừng êm.
- O7-O8: Viết `.dockerignore`, 2 Dockerfile nhiều giai đoạn (`sdk:10.0` -> `aspnet:10.0`), `.env` (`MSSV=dtc245200309`) và `compose.yaml` (`name: opsdemo-${MSSV}`, `BackendUrl=http://backendworker:8080`, `condition: service_healthy`). Chạy `docker compose up -d --build`, cả 2 container lên `(healthy)`, ca 3 trả `"runMode": "docker-compose"`.
- O9: Cài `Microsoft.Extensions.Http.Resilience` `10.11.1`, cấu hình `AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3`, backoff + jitter. Test ca 5-11 đạt (ca 6 trả `200` với `elapsedMs > 1000` sau 2 lần thử lại; ca 8 thử lại do `TimeoutRejectedException`; ca 10 trả `503` sau 4 lần thử).
- O10-O11: Thêm `POST /api/jobs` chuyển tiếp `Idempotency-Key` và đủ 18 ca trong `requests.http` (`Idempotency-Key: dtc245200309-bai-01`). Kiểm tra `docker compose stop` in `Worker dang dung (SIGTERM)... Tam biet!`, `docker compose kill` ra `Exited (137)`, dung lượng image khoảng `343 MB` so với SDK `1.3 GB`.

### Phần 3 - EduSubmitCompose (E1-E7)
- E1-E2: Chép mã nguồn Bài 7 sang `EduSubmitCompose`, thêm `/health`, chế độ `--health`, `return 0;` và tên máy vào trang chào cho `Submission.Api` và `Notification.Api`, build 0 lỗi.
- E3-E4: Tạo `.dockerignore`, 4 Dockerfile trong `docker/` (2 API dùng `aspnet:10.0`, worker và client dùng `runtime:10.0`), `.env` (`MSSV=dtc245200309`) và `compose.yaml` (`name: edusubmit-${MSSV}`, RabbitMQ healthcheck `check_port_connectivity`).
- E5-E7: Build cả profile `client` và chạy `docker compose up -d`, kiểm tra `docker compose ps` (4 container Up, 3 healthy), chạy `docker compose run --rm realtime-client` nhận điểm qua SignalR, kiểm thử `requests.http`.

## 3. Ảnh minh chứng

### B1 - OpsDemo chạy tay 2 tiến trình và ca 4
![B1 - OpsDemo dotnet run](anh/B1.png)

### B2 - OpsDemo chạy bằng Docker Compose và ca 3
![B2 - OpsDemo compose ps](anh/B2.png)

### B3 - OpsDemo retry khi Backend trả 503 (ca 6 và log WebApi)
![B3 - OpsDemo retry](anh/B3.png)

### B4 - EduSubmitCompose `docker compose ps`
![B4 - EduSubmit compose ps](anh/B4.png)

### B5 - Máy khách `realtime-client` trong container và tab Connections
![B5 - EduSubmit realtime client](anh/B5.png)

### B6 - Kiểm thử `requests.http` của EduSubmitCompose (ca 5)
![B6 - EduSubmit requests.http ca 5](anh/B6.png)

## 4. Phá thử (PT1-PT4)

| Ca | Dự đoán trước khi chạy | Kết quả thật | Ảnh | Giải thích |
| --- | --- | --- | --- | --- |
| PT1 | Khi bật `lose-reply` 1 lần, Backend xử lý xong rồi mới trả 500 nên WebApi sẽ retry. Không có `Idempotency-Key` (ca 13) sẽ tạo thành 2 task trùng; có `Idempotency-Key` (ca 15) thì Backend nhận ra khóa trùng và chỉ tạo 1 task (`replay: true`). | | [PT1a.png](anh/PT1a.png), [PT1b.png](anh/PT1b.png) | |
| PT2 | Dừng `grading-worker` thì `Submission.Api` vẫn nhận bài 202, máy khách chờ 15 giây rồi timeout, bài nộp nằm chờ trong queue bền `edusubmit.grading.jobs` (`Ready = 3`, `Consumers = 0`). Bật lại worker thì chấm bù đủ các bài chờ. | | [PT2a.png](anh/PT2a.png), [PT2b.png](anh/PT2b.png) | |
| PT3 | Dừng `rabbitmq` thì ca 9 nộp bài báo lỗi 500, trong khi ca 1 `/health` của `Submission.Api` vẫn trả 200 `Healthy` vì `/health` chỉ kiểm tra tiến trình còn sống. Bật lại `rabbitmq` và chờ khởi động xong thì nộp bài mới chạy lại bình thường. | | [PT3a.png](anh/PT3a.png), [PT3b.png](anh/PT3b.png) | |
| PT4 | Sửa `RabbitMq__HostName` của `grading-worker` thành `localhost` thì worker sẽ lỗi kết nối và thoát vì `localhost` bên trong container là chính container đó chứ không phải container `rabbitmq`. Sửa lại thành `rabbitmq` thì worker chạy bình thường. | | [PT4.png](anh/PT4.png) | |

## 5. Giải thích ngắn các kỹ thuật vận hành

1. Phân biệt `/health` (liveness) và `/health/ready` (readiness): `/health` chỉ kiểm tra tiến trình còn sống để Docker đánh dấu container `(healthy)`, còn `/health/ready` kiểm tra thêm phụ thuộc (ví dụ `WebApi` có gọi được `BackendWorker` hay không).
2. Vì sao cần `AttemptTimeout`, `TotalRequestTimeout` và `Idempotency-Key` khi dùng retry: đặt `client.Timeout = 5s` sẽ cắt ngang cả chuỗi retry nên phải tách timeout từng lần thử (`2s`) và tổng chuỗi (`15s`). Khi gặp lỗi mất phản hồi (`lose-reply`), retry có thể gửi lại `POST` nên cần `Idempotency-Key` để đảm bảo lũy đẳng, không tạo dữ liệu trùng.
3. Vì sao trong Docker Compose dùng tên service (`backendworker`, `rabbitmq`) thay vì `localhost`: mỗi container có network namespace riêng nên `localhost` chỉ trỏ về chính container đó; mạng nội bộ của Docker Compose phân giải tên service sang địa chỉ của container tương ứng.

