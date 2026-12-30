# Bài 8 – Phát triển ứng dụng phân tán

**Sinh viên:** Hoàng Thị Kiều Anh · **MSSV:** `dtc245200107` · **Lớp:** CNTTK23E

## Tình trạng thực hiện

Thư mục bài có hai solution .NET 10: `OpsDemo` và `EduSubmitCompose`. EduSubmit tái sử dụng năm project nguồn Bài 7. Các file Docker, compose, requests và mã OpsDemo đã được chuẩn bị. Build .NET cục bộ được kiểm tra; kiểm thử có RabbitMQ và các ca phá thử cần Docker Engine, nhưng Docker CLI/Engine không hiện diện trong phiên làm việc này. Vì vậy kết quả container, số liệu chạy và ảnh màn hình thật chưa được xác nhận. Không có ảnh minh chứng được tạo giả.

## Kiến trúc

### OpsDemo

- `WebApi`: cổng 5000 bên host, cổng 8080 trong container; chuyển tiếp status, work, jobs và danh sách task tới BackendWorker. `HttpClient` resilience đặt retry tối đa 3 lần và timeout tổng 8 giây.
- `BackendWorker`: cổng host 5100; API status/work/jobs/fault/tasks và BackgroundService. Idempotency-Key dùng map key tới jobId.
- `src/Shared/StudentInfo.cs`: MSSV dùng chung.

Chạy: `docker compose up -d --build`; kiểm tra: `docker compose ps`, `docker compose logs -f`. Các cấu hình chạy trong `compose.yaml`; `DEMO__Value` ghi đè giá trị appsettings theo quy tắc cấu hình .NET. Liveness `/health` chỉ xác nhận tiến trình API; readiness `/health/ready` gọi backend.

Dockerfile build bằng SDK 10.0 rồi chạy bằng ASP.NET 10.0. Compose DNS cho phép WebApi gọi `http://backendworker:8080`; `depends_on: service_healthy` đợi healthcheck. Retry dùng giới hạn, backoff và jitter theo handler chuẩn Microsoft; cần đo lại hành vi với Docker.

`requests.http` chứa 18 yêu cầu (ca 17 cố ý gửi JSON lỗi; ca 18 bổ sung replay). Chưa chạy các ca do Docker không có. Lose-reply hiện mô phỏng HTTP 503 sau khi lưu task, do đó chưa đại diện hoàn toàn cho mất kết nối sau khi backend xử lý.

### EduSubmitCompose

Năm project: Contracts (message/DTO), Submission.Api (nhận bài và publish grading job), Grading.Worker (chấm và publish event), Notification.Api (nhận event, lưu kết quả và phát SignalR), RealtimeClient (theo dõi SignalR). RabbitMQ queue bền `edusubmit.grading.jobs` được khai báo bởi source Bài 7; Notification API bind exchange/routing key trong source đó.

Chạy: `docker compose --profile client build`, `docker compose up -d`, rồi `docker compose run --rm realtime-client`. RabbitMQ hostname nội bộ là `rabbitmq`, hostname container là `rmq-dtc245200107`. Cổng management 15672. Dockerfile dùng SDK 10.0 và ASP.NET/.NET Runtime tương ứng. `requests.http` có 9 ca; `@id` cần cập nhật từ phản hồi POST thực tế.

## Phá thử

| Ca | Dự đoán trước khi chạy | Kết quả thực tế | Khôi phục |
|---|---|---|---|
| PT1 mất phản hồi | Không có key có thể tạo task trùng khi retry; cùng key chỉ tạo một jobId | Chưa chạy: Docker chưa khả dụng | Tắt fault và xem `/api/tasks` |
| PT2 dừng Grading.Worker | Queue bền giữ job Ready, consumer về 0; khởi động worker thì xử lý bù | Chưa chạy | `docker compose start grading-worker` |
| PT3 dừng RabbitMQ | API phụ thuộc broker; health/readiness hoặc publish sẽ lỗi; sau khi broker lên cần xác nhận kết nối lại | Chưa chạy | `docker compose start rabbitmq` |
| PT4 hostname localhost | Worker trỏ vào chính container, không tìm được broker | Chưa chạy | Đặt lại `RabbitMq__HostName=rabbitmq` |

## Minh chứng

Thư mục `anh/` được giữ sẵn. B1–B6 và PT1a/PT1b/PT2a/PT2b/PT3a/PT3b/PT4 chưa có vì môi trường không cung cấp Docker và công cụ chụp màn hình desktop. Cần chạy các bước trên máy có Docker Desktop, chụp màn hình thật và lưu đúng tên theo đề. Không có dữ liệu chạy thực tế để ghi jobId/submissionId, HTTP status hay log trong bảng trên.
