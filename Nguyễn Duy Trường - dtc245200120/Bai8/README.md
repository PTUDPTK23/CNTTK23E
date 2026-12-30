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

### Kiểm thử cấu hình phân lớp (OpsDemo — Bước 2)

Trong `OpsDemo/src/WebApi/Program.cs`, các nguồn cấu hình được nạp theo thứ tự **nguồn sau ghi đè nguồn trước**:

1. `appsettings.json` (thấp nhất — giá trị mặc định).
2. `appsettings.Development.json` (ghi đè khi `ASPNETCORE_ENVIRONMENT=Development`).
3. Biến môi trường có tiền tố `DEMO_` (`AddEnvironmentVariables("DEMO_")`, ví dụ `DEMO_RunMode` → khóa `RunMode`).
4. Tham số dòng lệnh (`AddCommandLine(args)`, ví dụ `--RunMode=dong-lenh` — cao nhất).

Kết quả chạy thực tế `GET http://localhost:5000/api/config`:

| Lần chạy | Nguồn ưu tiên thắng | JSON thực tế |
| --- | --- | --- |
| 1 (`Production`) | `appsettings.json` | `{"student":"dtc245200120","runMode":"appsettings.json","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":16368}` |
| 2 (`Development`) | `appsettings.Development.json` | `{"student":"dtc245200120","runMode":"appsettings.Development.json","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":14192}` |
| 3 (`DEMO_RunMode=bien-moi-truong`) | Biến môi trường `DEMO_` | `{"student":"dtc245200120","runMode":"bien-moi-truong","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":964}` |
| 4 (`DEMO_RunMode=bien-moi-truong` + `--RunMode=dong-lenh`) | Dòng lệnh `--RunMode` | `{"student":"dtc245200120","runMode":"dong-lenh","backendUrl":"http://localhost:5100","machine":"DESKTOP-143FKPD","processId":23572}` |

Thứ tự ưu tiên thực tế: **Dòng lệnh (`--RunMode`) > Biến môi trường (`DEMO_RunMode`) > `appsettings.Development.json` > `appsettings.json`**.

### Kiểm thử Health check hai mức (OpsDemo — Bước 5)

| Thời điểm | `GET :5000/health` (Liveness) | `GET :5000/health/ready` (Readiness) | `GET :5000/api/status` | Trạng thái `webapi` trong `docker compose ps` |
| --- | --- | --- | --- | --- |
| Bình thường | `200 Healthy` | `200 Healthy` | `200` (`elapsedMs: 26`) | `Up (healthy)` |
| Sau `docker compose stop backendworker` | `200 Healthy` | `503 Unhealthy` | `503` (`elapsedMs: 5963`, `Name or service not known (backendworker:8080)`) | `Up 23 seconds (healthy)` |

- **Liveness (`/health`, `Predicate = _ => false`)**: Chỉ hỏi "tiến trình WebApi còn sống và trả lời HTTP được không?" — không gọi sang dịch vụ phụ thuộc, để Docker không khởi động lại `webapi` một cách vô ích khi lỗi nằm ở `backendworker`.
- **Readiness (`/health/ready`, tag `"ready"`)**: Hỏi "WebApi đã sẵn sàng phục vụ nghiệp vụ (gọi được Backend) chưa?" — khi `backendworker` dừng, endpoint này trả `503 Unhealthy` dù container `webapi` vẫn hiển thị `Up (healthy)`.

## 4. Bảng phá thử bắt buộc

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Ảnh minh chứng | Giải thích nguyên nhân |
| --- | --- | --- | --- | --- | --- |
| PT1 | OpsDemo `lose-reply`: POST không khóa (PT1a) rồi có `Idempotency-Key` (PT1b) | _(Sẽ ghi trước khi chạy PT1)_ | | | |
| PT2 | Dừng `grading-worker`, nộp 3 bài (`--no-deps`), rồi start lại | _(Sẽ ghi trước khi chạy PT2)_ | | | |
| PT3 | Dừng `rabbitmq`: ca 9 và ca 1; start lại, nộp bài mới | _(Sẽ ghi trước khi chạy PT3)_ | | | |
| PT4 | `RabbitMq__HostName: localhost` cho `grading-worker` | _(Sẽ ghi trước khi chạy PT4)_ | | | |
