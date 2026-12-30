# Bài 8 – Vận hành hệ thống phân tán bằng Docker Compose

- Sinh viên: Nguyễn Công Vĩnh – MSSV: dtc251200016 – Lớp: CNTT K23E
- Môn: Phát triển ứng dụng phân tán – GV: TS. Dương Thu Mây

## 1. Cấu trúc thư mục

```
Bai8/
├── OpsDemo/            WebApi (5000) gọi BackendWorker (5100): cấu hình, health check, retry, Idempotency-Key
├── EduSubmitCompose/   EduSubmit Bài 7 chạy bằng Docker Compose (4 Dockerfile trong docker/)
└── anh/                B1–B6, PT1a, PT1b, PT2a, PT2b, PT3a, PT3b, PT4
```

## 2. Cách chạy

OpsDemo (đứng trong `OpsDemo`):
```
docker compose up -d --build
docker compose ps
```

EduSubmit (đứng trong `EduSubmitCompose`, tắt OpsDemo trước bằng `docker compose down`):
```
docker compose --profile client build
docker compose up -d
docker compose run --rm realtime-client
```

## 3. Ảnh kết quả

| Ảnh | Nội dung |
|---|---|
| B1 | ![B1](anh/B1.png) |
| B2 | ![B2](anh/B2.png) |
| B3 | ![B3](anh/B3.png) |
| B4 | ![B4](anh/B4.png) |
| B5 | ![B5](anh/B5.png) |
| B6 | ![B6](anh/B6.png) |

## 4. Phá thử

| Ca | Thao tác | Dự đoán (viết trước khi chạy) | Kết quả thấy | Ảnh | Giải thích |
|---|---|---|---|---|---|
| PT1 | OpsDemo: bật `lose-reply`, POST không có Idempotency-Key (a) rồi có Idempotency-Key (b) | a) Không có khóa: Backend không biết là gửi lại nên làm 2 lần, có 2 task. b) Có cùng khóa: Backend nhận ra đã làm rồi nên chỉ có 1 task. | (chưa chạy) | ![PT1a](anh/PT1a.png) ![PT1b](anh/PT1b.png) | (chưa ghi) |
| PT2 | Dừng grading-worker, nộp 3 bài, rồi bật lại | Vẫn nộp được bài nhưng 3 bài đó bị mất vì không có ai chấm. | (chưa chạy) | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) | (chưa ghi) |
| PT3 | Dừng rabbitmq, gửi ca 9 và ca 1; bật lại, nộp bài mới | Nộp bài báo lỗi, không nộp được. Hỏi /health thì API vẫn trả lời Healthy. | (chưa chạy) | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) | (chưa ghi) |
| PT4 | Đặt `RabbitMq__HostName: localhost` cho grading-worker | Worker không tìm thấy RabbitMQ nhưng vẫn chạy và chờ. | (chưa chạy) | ![PT4](anh/PT4.png) | (chưa ghi) |

## 5. Trả lời câu hỏi

**Câu 1. Image và container khác nhau thế nào?**

(chưa ghi – cần kết quả `docker images` và `docker compose ps` trên máy em)

**Câu 2. Vì sao phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`?**

(chưa ghi – dẫn ảnh PT4)

**Câu 3. Ở PT1, một job thành hai task là dạng lỗi gì? Idempotency-Key sửa thế nào?**

(chưa ghi – cần số task và mã job thật)
