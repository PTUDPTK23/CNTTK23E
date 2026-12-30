# Bài 8 — Vận hành hệ thống phân tán bằng Docker Compose

Sinh viên: **Đàm Văn Việt — dtc245200682**, lớp CNTT K23E. Email: dtc245200682@ictu.edu.vn.

Đề đã đọc: `Bai8_Van-hanh-Docker-Compose_Bai-giang.pdf` và `Bai8_Huong-dan-lam-bai_SV.pdf`. Chưa có tệp `README-mau_Bai8.md` riêng trong tài liệu được cung cấp; báo cáo này bám các mục và thang điểm trong hai PDF.

## Dự đoán ghi trước khi chạy phá thử

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1a | lose-reply, POST không khóa | Backend đã làm xong nhưng trả 500; WebApi retry khiến một job có hai task | Chưa chạy | Retry không biết thao tác trước đã hoàn thành | Chưa chụp |
| PT1b | lose-reply, POST có khóa | Retry cùng khóa trả lại task cũ, chỉ thêm một task | Chưa chạy | Backend lưu kết quả theo Idempotency-Key | Chưa chụp |
| PT2 | Dừng worker, nộp ba bài, bật worker | API vẫn 202, Ready 3 và Consumers 0; bật lại thì chấm đủ theo thứ tự | Chưa chạy | Hàng đợi durable và persistent messages giữ job khi worker tắt | Chưa chụp |
| PT3 | Dừng RabbitMQ, POST và health, bật lại | POST 503 do Bài 7 đã bắt lỗi; health vẫn 200; worker và Notification tự khôi phục kết nối | Chưa chạy | Liveness nông không xác nhận phụ thuộc chung | Chưa chụp |
| PT4 | Đặt localhost cho worker | Worker kết nối 127.0.0.1 trong chính container và thoát; đổi về rabbitmq sẽ chạy lại | Chưa chạy | DNS tên service dùng cho giao tiếp giữa container | Chưa chụp |

## Tiêu chí phải đối chiếu

| Tiêu chí riêng Bài 8 | Điểm | Phạm vi |
|---|---:|---|
| Chạy được | 4 | B1–B6, hai Dockerfile OpsDemo, bốn Dockerfile EduSubmit, compose, health, MSSV khớp |
| Phá thử có ảnh | 2 | PT1–PT4 có dự đoán, kết quả, giải thích và ảnh thật |
| Giải thích | 2 | Ba câu trả lời bằng số liệu, mã job và ảnh trên máy |
| requests.http | 1 | OpsDemo ít nhất 12 ca, EduSubmit ít nhất 8 ca, có mong đợi |
| Git & PR | 1 | Ít nhất 8 commit theo bước, PR đúng tên, không bin/obj |
| Cộng điểm | ≤0,5 | BT4 Analytics.Worker, cần chạy và có ảnh |
