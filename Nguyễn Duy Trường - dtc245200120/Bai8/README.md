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

## 4. Bảng phá thử bắt buộc

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Ảnh minh chứng | Giải thích nguyên nhân |
| --- | --- | --- | --- | --- | --- |
| PT1 | OpsDemo `lose-reply`: POST không khóa (PT1a) rồi có `Idempotency-Key` (PT1b) | _(Sẽ ghi trước khi chạy PT1)_ | | | |
| PT2 | Dừng `grading-worker`, nộp 3 bài (`--no-deps`), rồi start lại | _(Sẽ ghi trước khi chạy PT2)_ | | | |
| PT3 | Dừng `rabbitmq`: ca 9 và ca 1; start lại, nộp bài mới | _(Sẽ ghi trước khi chạy PT3)_ | | | |
| PT4 | `RabbitMq__HostName: localhost` cho `grading-worker` | _(Sẽ ghi trước khi chạy PT4)_ | | | |
