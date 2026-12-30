# Bài 8 – Phần 3: EduSubmitCompose

Thư mục này là bản Bài 7 được đưa vào Docker Compose. Nghiệp vụ submit, grading, RabbitMQ và SignalR được giữ nguyên; hai API có thêm `/health` để Docker kiểm tra tiến trình.

## Build và chạy

Tại thư mục `EduSubmitCompose`:

```powershell
docker compose --profile client build
docker compose up -d
docker compose ps
```

Compose chạy RabbitMQ cùng ba service .NET. RabbitMQ được khai báo healthy khi cổng AMQP sẵn sàng; các service .NET chờ điều kiện đó trước khi khởi động. API dùng cổng host 5200 và 5300, còn các container dùng cổng 8080. `Grading.Worker` không mở cổng host.

Chạy máy khách SignalR:

```powershell
docker compose run --rm realtime-client
```

Gửi các ca còn lại từ `requests.http`. Sau khi hoàn tất:

```powershell
docker compose down
```

## Compose và Dockerfile

- RabbitMQ dùng image `rabbitmq:3-management`, hostname `rmq-${MSSV}`, cổng 5672 và trang quản trị 15672.
- `Submission.Api`, `Notification.Api` và `Grading.Worker` có image riêng được build nhiều giai đoạn.
- `realtime-client` nằm trong profile `client`; lệnh `up -d` không tự chạy nó.
- Hai API có Docker health check gọi chế độ `--health` nội bộ vì image ASP.NET không cài curl.
- Các service có `restart: on-failure`; máy khách theo profile vẫn chỉ chạy khi gọi `docker compose run`.

## Phần 5 – bài cộng điểm

### BT3: RabbitMQ chưa sẵn sàng

- `Grading.Worker` thử kết nối lại sau 1, 2, 4 và 8 giây, mỗi khoảng cộng jitter ngẫu nhiên tối đa 250 ms. Nếu cả bốn lần retry thất bại, tiến trình ghi lỗi rồi thoát mã 1; Compose có thể khởi động lại nhờ `restart: on-failure`.
- `Submission.Api` giữ submission ở trạng thái `Failed` khi publish thất bại và trả HTTP 503 với loại lỗi RabbitMQ.
- Khi RabbitMQ đang tắt, job `36101` trả 503 và GET trạng thái trả `Failed`. Worker khởi động trước broker đã ghi retry khoảng 1.17, 2.15, 4.07 và 8.20 giây. Sau khi broker lên, worker được Compose khởi động lại và kết nối thành công.

### BT4: Analytics.Worker

- Thêm Dockerfile nhiều giai đoạn cho Analytics.Worker và service trong Compose, không sửa mã nguồn của worker.
- Kiểm tra `rabbitmqctl list_bindings`: queue `edusubmit.analytics.submission-events` bind vào `edusubmit.submission.events` bằng routing key `submission.*`.
- Submission `36102` được chấm điểm 8. Analytics.Worker log cả `submission.received` và `submission.graded`; bộ đếm lần lượt thành 1 bài nhận và 1 bài chấm.

## Kết quả build/chạy đã quan sát

`dotnet build EventDrivenNotificationSystem.slnx` thành công, không cảnh báo/lỗi. Build Compose tạo image cho các service, gồm Analytics.Worker. RabbitMQ và hai API đạt `(healthy)`, worker chạy và đăng ký consumer. `docker compose run --rm realtime-client` đã nộp submission `36105` và nhận SignalR `SubmissionGraded` với điểm 8.
