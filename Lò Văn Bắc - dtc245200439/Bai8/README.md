# Bài 8 - Lò Văn Bắc - DTC245200439

Thư mục làm bài dành cho sinh viên Lò Văn Bắc, MSSV `dtc245200439`.  
MSSV được đồng bộ trong `OpsDemo/src/Shared/StudentInfo.cs`, `.env` của cả hai project và `EduSubmitCompose/src/EduSubmit.Contracts/StudentInfo.cs`.

## Cấu trúc

- `OpsDemo/`: WebApi và BackendWorker, Dockerfile, Docker Compose, retry và Idempotency-Key.
- `EduSubmitCompose/`: bốn Dockerfile, Compose cho EduSubmit và RabbitMQ.
- `anh/`: ảnh B1-B6 và các ảnh phá thử PT1-PT4.

## Kết quả chạy trên máy

Điền kết quả thực tế sau khi chạy. Không ghi kết quả mẫu thay cho kết quả máy của em.

| Mục | Kết quả |
|---|---|
| MSSV | dtc245200439 |
| Mã job Bài 8 (4 số cuối x 100 + 1) | 43901 |
| Mã bài nộp EduSubmit đầu tiên | 43901 |
| Mã bài nộp EduSubmit kiểm thử thứ hai | 43902 |
| Docker Compose OpsDemo | 2 container đều Up, cả hai đều Healthy |
| Docker Compose EduSubmit | 4 container Up; RabbitMQ, Submission.Api và Notification.Api đều Healthy |

## Bảng phá thử

| Ca | Thao tác | Dự đoán trước | Kết quả thật | Ảnh | Giải thích |
|---|---|---|---|---|---|
| PT1 | OpsDemo lose-reply, POST không khóa rồi có khóa | Cần ghi trước | Cần ghi sau khi chạy | ![](anh/PT1a.png) ![](anh/PT1b.png) | Phản hồi mất là send-omission; Idempotency-Key làm retry an toàn và trả kết quả cũ |
| PT2 | Dừng grading-worker, nộp 3 bài, start lại | Cần ghi trước | Cần ghi sau khi chạy | ![](anh/PT2a.png) ![](anh/PT2b.png) | Hàng đợi bền giữ job; API vẫn trả 202; worker start lại chấm đúng thứ tự |
| PT3 | Dừng RabbitMQ, kiểm tra ca 9 và ca 1, start lại | Cần ghi trước | Cần ghi sau khi chạy | ![](anh/PT3a.png) ![](anh/PT3b.png) | RabbitMQ là phụ thuộc chung; `/health` nông vẫn 200 nhưng POST có thể thất bại |
| PT4 | Đặt `RabbitMq__HostName: localhost` cho grading-worker | Cần ghi trước | Cần ghi sau khi chạy | ![](anh/PT4.png) | Trong container `localhost` là chính worker, không phải máy chủ RabbitMQ |

## Ba câu giải thích

1. **Image và container khác nhau thế nào?**  
   Dán kết quả `docker images` và `docker compose ps` của máy. Nêu rằng image là gói chỉ đọc, còn container là bản đang chạy của image.

2. **Vì sao Compose dùng `RabbitMq__HostName: rabbitmq` thay vì `localhost`?**  
   Dùng kết quả PT4 để giải thích: trong container `localhost` chỉ trỏ vào chính container worker, còn tên `rabbitmq` được Docker DNS phân giải tới container RabbitMQ.

3. **PT1: một job thành hai task do lỗi nào và Idempotency-Key sửa thế nào?**  
   Ghi số task và mã job thật trên máy. Nêu bỏ sót khi gửi, retry POST, lũy đẳng và khóa cũ trả replay.

## Lệnh thường dùng

```powershell
cd "E:\Bài8\Lò Văn Bắc - DTC245200439\Bai8\OpsDemo"
docker compose up -d --build
docker compose ps
docker compose logs -f webapi

cd "E:\Bài8\Lò Văn Bắc - DTC245200439\Bai8\EduSubmitCompose"
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose down
```
