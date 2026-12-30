# Bài 8 – Tiến độ và kết quả

Phần 2 nằm trong [OpsDemo](</C:/Users/duyva/OneDrive/Tài liệu/git/bài 8/OpsDemo/README.md>), Phần 3 nằm trong [EduSubmitCompose](</C:/Users/duyva/OneDrive/Tài liệu/git/bài 8/EduSubmitCompose/README.md>).

## Phần 4 – Kết quả phá thử

| Ca | Dự đoán | Kết quả quan sát |
| --- | --- | --- |
| PT1a – POST không có Idempotency-Key | Backend đã lưu task trước khi giả lập mất phản hồi; WebApi retry nên cùng job có thể tạo task trùng. | Job `36101` trả 201 sau một lần retry; Backend có **2 task** cho job này. Log ghi lần retry đầu nhận HTTP 500. |
| PT1b – POST có Idempotency-Key | Retry gửi lại cùng key; Backend trả task cũ, không thêm task. | Job `36102` trả 200, `replay=true`; Backend có **1 task** cho job. |
| PT2 – dừng Grading.Worker | Hai job đã publish vẫn nằm trong durable queue; khi worker lên lại, queue được xử lý. | Lúc worker dừng: `messages_ready=2`, `messages_unacknowledged=0`. Sau khi bật: Ready về 0, cả `36101` và `36102` được chấm, điểm 10. |
| PT3 – dừng RabbitMQ | API không thể publish và trả 503; sau khi bật broker, có thể gửi job mới. | Khi RabbitMQ tắt, submission `36103` trả HTTP 503 và bị gỡ khỏi store. Sau khi RabbitMQ healthy, submission `36104` nhận 202 rồi được chấm điểm 8; không cần restart API. |
| PT4 – đổi host worker sang `localhost` | `localhost` trỏ vào chính container worker, không phải RabbitMQ; consumer không kết nối được. | Sau khi sửa startup, worker log `BrokerUnreachableException` và thoát mã 1. Khôi phục `RabbitMq__HostName: rabbitmq`, chạy lại Compose thì worker ở trạng thái Up. |

Sau lần PT4 đã khôi phục, mình gửi thêm một job kiểm tra: submission `36101` nhận 202, Notification.Api nhận trạng thái `Graded`, điểm 8.

## Phần 5 – BT3 và BT4

- **BT3:** Tắt RabbitMQ rồi POST submission `36101`: API trả 503 kèm `BrokerUnreachableException`; GET trạng thái trả `Failed`. Khởi động Grading.Worker trước broker cho thấy các retry 1.17, 2.15, 4.07, 8.20 giây. Khi lượt retry đầu hết, `restart: on-failure` khởi động worker lại; worker kết nối được sau khi broker mở cổng AMQP.
- **BT4:** Compose có thêm Analytics.Worker. RabbitMQ xác nhận queue `edusubmit.analytics.submission-events` bind vào exchange `edusubmit.submission.events` bằng `submission.*`. Job `36102` được chấm điểm 8; Analytics.Worker nhận cả `submission.received` và `submission.graded` (bộ đếm 1/1).

## Phần 2 – kiểm tra retry đã chạy

- Cấu hình trong container: `runMode=docker-compose`, `backendUrl=http://backendworker:8080`.
- Gọi bình thường trả 200 sau 54 ms.
- Hai lỗi 503 rồi thành công trả 200 sau 1.781 ms.
- Một lần timeout do Backend chậm 3 giây rồi thành công sau 2.992 ms.
- Mười lỗi 503 hết bốn lượt thử, trả 503 sau 4.111 ms.

## Giới hạn bằng chứng

Các kết quả trên được lấy từ API, `docker compose ps`, log và trạng thái queue thật. Docker BuildKit không đọc được trực tiếp thư mục OneDrive trong sandbox, nên runtime được chạy từ bản sao tạm của đúng source tree; file Compose PT4 trong workspace vẫn giữ host `rabbitmq`. Mình chưa tạo ảnh desktop PNG cho B1–B7 và PT1a, PT1b, PT2a, PT2b, PT3a, PT3b, PT4 vì phiên làm việc không có công cụ chụp giao diện. Mình không thay bằng ảnh dựng; các ca có thể chụp lại theo lệnh trong README từng phần.
