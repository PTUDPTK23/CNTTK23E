# Bài 8 - Hoàng Văn Tuấn - dtc245200758

## Phạm vi
- OpsDemo: WebApi + BackendWorker, Docker Compose, health, retry, timeout, Idempotency-Key, graceful shutdown.
- EduSubmitCompose: code Bài 7 mẫu đã tùy chỉnh MSSV dtc245200758, 4 Dockerfile, compose, RabbitMQ, realtime client.
- Thư mục mới riêng để không sửa Bai6/Bai7 cũ.

## Chạy
```powershell
cd OpsDemo
docker compose up -d --build
docker compose ps

cd ..\EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps
```

## MSSV
- OpsDemo: `dtc245200758`, job bắt đầu `75801`.
- EduSubmit: `dtc245200758`, submission bắt đầu `75801`.

## Ảnh minh chứng
Thư mục `anh/` sẽ chứa B1.png ... B6.png, PT1a.png ... PT4.png.

## PT1 - Backend mất phản hồi
Dự đoán: POST không có Idempotency-Key sẽ tạo 2 task nếu lose-reply xảy ra ở lần đầu và retry POST; POST có key sẽ replay cùng task.
Kết quả thật: cập nhật sau khi chạy ca 12–16.

## PT2 - Dừng Grading.Worker
Dự đoán: submission vẫn vào queue, worker dừng thì Ready tăng, Consumers giảm; start lại worker sẽ chấm theo thứ tự.
Kết quả thật: cập nhật sau khi chạy PT2.

## PT3 - Dừng RabbitMQ
Dự đoán: API submit khi RabbitMQ tắt sẽ lỗi kết nối; /health chỉ hỏi tiến trình API, không hỏi RabbitMQ.
Kết quả thật: cập nhật sau khi chạy PT3.

## PT4 - localhost cho worker
Dự đoán: worker trong container dùng localhost là chính container worker, không thấy RabbitMQ service; worker thoát/restart.
Kết quả thật: cập nhật sau khi chạy PT4.

# ẢNH MINH CHỨNG BÀI 8

## 1. OpsDemo

### B1 - Build và chạy OpsDemo
![B1](anh/B1.png)

### B2 - WebApi hoạt động
![B2](anh/B2.png)

### B3 - Health Check và log
![B3](anh/B3.png)

## 2. EduSubmitCompose

### B4 - Docker Compose
![B4](anh/B4.png)

### B5 - API hoạt động
![B5](anh/B5.png)

### B6 - Worker xử lý message
![B6](anh/B6.png)

## 3. Kiểm thử phá thử

### PT1
![PT1a](anh/PT1a.png)
![PT1b](anh/PT1b.png)

### PT2
![PT2a](anh/PT2a.png)
![PT2b](anh/PT2b.png)

### PT3
![PT3a](anh/PT3a.png)
![PT3b](anh/PT3b.png)

### PT4
![PT4](anh/PT4.png)
