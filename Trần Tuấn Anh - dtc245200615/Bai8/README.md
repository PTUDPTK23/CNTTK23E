# Bài 8 – Vận hành hệ thống phân tán

Trần Tuấn Anh · MSSV `dtc245200615`

## Chạy lại

Trong `OpsDemo`, chạy `dotnet build`. Để chạy trực tiếp, mở hai terminal và lần lượt dùng `dotnet run --project src/BackendWorker` và `dotnet run --project src/WebApi`. Khi chạy bằng Docker, giải phóng cổng 5000 và 5100 trước rồi dùng `docker compose up -d --build --wait`.

Trong `EduSubmitCompose`, chạy `docker compose --profile client build`, `docker compose up -d --wait` và `docker compose run --rm realtime-client`. Dùng `requests.http` để gửi các ca HTTP và cập nhật `@id` theo phản hồi lúc nộp bài. Dùng `docker compose down` trong từng thư mục để dừng hệ thống.

## Ảnh chụp PowerShell

| Ảnh | Minh chứng |
|---|---|
| [P0](anh/P0-Kiem-tra-chuan-bi.png) | Phiên bản .NET và hai project OpsDemo |
| [B1](anh/B1.png) | Hai tiến trình chạy trên Windows, WebApi gọi BackendWorker |
| [B2](anh/B2.png) | Hai container OpsDemo, địa chỉ Backend là tên service |
| [B3](anh/B3.png) | Hai lần retry sau 503, yêu cầu cuối trả 200 |
| [B4](anh/B4.png) | Trạng thái các container EduSubmit |
| [B5](anh/B5.png) | Client nhận điểm qua SignalR, tên kết nối và hostname RabbitMQ từ CLI |
| [B6](anh/B6.png) | Phản hồi HTTP ca 5 có `Graded` và MSSV |
| [PT1a](anh/PT1a.png), [PT1b](anh/PT1b.png) | So sánh số task khi retry POST có và không có khóa |
| [PT2a](anh/PT2a.png), [PT2b](anh/PT2b.png) | Hàng đợi khi worker dừng và log chấm sau khi bật lại |
| [PT3a](anh/PT3a.png), [PT3b](anh/PT3b.png) | Phản hồi khi RabbitMQ tắt và lần nộp mới sau khi bật lại |
| [PT4](anh/PT4.png) | Worker lỗi kết nối khi cấu hình `localhost` |

Ảnh B5 và PT2a dùng RabbitMQ CLI. Ảnh B6 dùng `Invoke-WebRequest` để gửi cùng yêu cầu HTTP với ca 5 trong `requests.http`.

## Kết quả quan sát

- **PT1:** Job `61501` không có khóa tạo hai task sau khi mất phản hồi và được thử lại. Job `61502` có khóa chỉ tạo một task. Backend nhận ra lần gửi lại và trả `replay: true`.
- **PT2:** Khi worker dừng, hàng đợi chấm có 3 tin sẵn sàng và 0 consumer. Sau khi bật worker, log ghi nhận lần lượt các bài `61503`, `61504` và `61505`.
- **PT3:** Khi RabbitMQ dừng, lệnh nộp bài trả HTTP 500 còn `/health` trả HTTP 200. Endpoint đó kiểm tra tiến trình API còn phản hồi. Sau khi bật RabbitMQ, lần chạy client mới nhận điểm 8. Compose đã tạo lại các container phụ thuộc trong lần chạy này nên mã bài nộp trong bộ nhớ bắt đầu lại từ `61501`.
- **PT4:** Khi worker dùng `localhost`, nó tìm RabbitMQ trong chính container worker và thoát vì kết nối thất bại. Cấu hình đã được trả về hostname service `rabbitmq`.
