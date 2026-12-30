# Chụp lại minh chứng Bài 8 trên desktop thật

Ngày 30/12/2026 đã chụp lại đủ 14 ảnh từ desktop Windows thật bằng PowerShell `System.Drawing.Graphics.CopyFromScreen` trong phiên đăng nhập, sau khi các lệnh chạy trong sandbox không truy cập được desktop. Tất cả ảnh là PNG 1920×1080, dưới 1 MB và đã mở xem trực tiếp. Tài liệu này giữ trình tự thao tác để có thể tái chụp khi cần; không dựng ảnh từ log.

## Quy tắc chung

1. Mở VS Code tại `C:\Users\TRUNG\Desktop\CNTTK23E\Đặng Quốc Trung - dtc245200016\Bai8`. Chạy `pwd`, `git rev-parse --short HEAD` ở terminal để ảnh có đường dẫn, MSSV và commit thật. Trong mỗi ảnh hiện đồng hồ trên thanh tác vụ, không để cửa sổ khác che thao tác/kết quả.
2. Dùng `Win+Shift+S` để chọn vùng bao gồm các cửa sổ liên quan, lưu đúng tên trong `Bai8\anh\`. Mở từng file PNG vừa lưu, phóng 100% và kiểm tra chữ đọc được; giữ mỗi file dưới 1 MB. Không sửa kết quả, mã commit hoặc dùng ảnh dựng lại.
3. Các dòng lỗi màu đỏ ở ca phá thử là kết quả mong đợi nếu ảnh cũng cho thấy thao tác gây lỗi. Ảnh B1–B6 của luồng bình thường phải hiển thị kết quả thành công rõ ràng.
4. Cổng máy thật: Ops 5000/5100; Edu 5200/5300; RabbitMQ Management `http://localhost:15672`. Trước mỗi nhóm, chạy `docker compose up -d --build` tại thư mục hệ thống tương ứng.

## Trình tự ảnh OpsDemo

| Tên | Thao tác và nội dung bắt buộc trong khung hình |
|---|---|
| B1.png | Tắt Ops Compose để nhường cổng. Hai terminal thật: `dotnet run --project src/BackendWorker` và `dotnet run --project src/WebApi` từ `OpsDemo`; VS Code REST Client gửi ca 4, HTTP 200 và MSSV. Chụp trước khi tắt hai tiến trình. |
| B2.png | Sau khi dừng hai `dotnet run`, chạy `docker compose up -d --build`, `docker compose ps`; thấy cả hai healthy. Cùng ảnh hiển thị `/api/config` ca 3 với `runMode=docker-compose` và `backendUrl=http://backendworker:8080`. |
| B3.png | Gửi ca 5 rồi ca 6 trong `OpsDemo/requests.http`. Bố trí response ca 6 HTTP 200, `elapsedMs`, và `docker compose logs --tail 35 webapi` có ít nhất hai dòng `Thu lai lan`. |
| PT1a.png | Gửi ca 11 (clear fault), ca 12 rồi ca 13. Gửi ca 16; trong ảnh có response ca 13 và `/api/tasks` với **hai** task cùng `jobId`/title của ca 13. |
| PT1b.png | Gửi ca 14 rồi ca 15 với key mới chưa dùng ở lần chạy này. Gửi ca 16; trong ảnh có response ca 15 `replay=true` và **một** task của job đó. |

Sau PT1, tắt Ops Compose nếu cần giải phóng cổng: `docker compose down`.

## Trình tự ảnh EduSubmit

| Tên | Thao tác và nội dung bắt buộc trong khung hình |
|---|---|
| B4.png | Trong `EventDrivenNotificationSystem`, chạy `docker compose up -d --build`, `docker compose --profile client build`, `docker compose ps`; RabbitMQ, Submission.Api, Notification.Api healthy, Grading.Worker chạy. |
| B5.png | Chạy `docker compose --profile client run --rm realtime-client`; giữ terminal hiển thị submission ID và điểm SignalR. Bên cạnh là RabbitMQ Management tab **Connections** với kết nối Grading.Worker/Notification.Api mang MSSV. |
| B6.png | VS Code: `requests.http` bên trái đang ở ca 5, response của đúng submission ID vừa nộp bên phải: HTTP 200, `status=Graded`, `studentId=dtc245200016`, `score`. Cập nhật `@id` từ ca 4 trước khi chạy ca 5. |
| PT2a.png | `docker compose stop grading-worker`; chạy `docker compose --profile client run --rm --no-deps realtime-client` và chờ client timeout; nộp ca 4 thêm 2 lần. Ảnh thấy terminal timeout và RabbitMQ Management tab **Queues** hàng `edusubmit.grading.jobs`, Ready ít nhất 2, Consumers=0. |
| PT2b.png | `docker compose start grading-worker`; chờ khoảng 10 giây, chạy `docker compose logs --tail 30 grading-worker`. Ảnh thấy log chấm các ID đã nằm trong queue, có MSSV và giờ. |
| PT3a.png | `docker compose stop rabbitmq`; gửi ca 9 nhận HTTP 503 với `Failed`, sau đó ca 1 vẫn HTTP 200; chạy `docker compose ps`. Chụp chung cả ba kết quả. |
| PT3b.png | `docker compose start rabbitmq`; chờ 25–30 giây. Nộp bài **mới** bằng realtime-client hoặc ca 4 rồi ca 5 với ID mới; ảnh thấy `Graded`/điểm sau phục hồi. |
| PT4.png | Trong `compose.yaml`, tạm sửa **chỉ** `grading-worker` thành `RabbitMq__HostName: localhost`. Chạy `docker compose up -d`, `docker compose ps -a`, `docker compose logs --tail 25 grading-worker`. Ảnh đồng thời thấy dòng localhost trong VS Code và log `BrokerUnreachableException`. Sau ảnh, sửa lại `rabbitmq`, `docker compose up -d`, xác nhận worker Up. |
| B7.png | Nộp bài mới; chạy `docker compose logs --tail 35 analytics-worker` và mở Management tab Exchanges → `edusubmit.submission.events` → Bindings. Ảnh có log `submission.received`, `submission.graded` cùng ID, MSSV và binding Analytics. |

Sau khi tái chụp, mở lần lượt 14 file, kiểm tra README link ảnh, rồi chạy:

```powershell
dotnet build .\OpsDemo\OpsDemo.slnx
dotnet build .\EventDrivenNotificationSystem\EventDrivenNotificationSystem.slnx
powershell -ExecutionPolicy Bypass -File .\tests\smoke.ps1 -SkipCompose
git status -sb
```

Đã xem trực tiếp đủ 13 ảnh bắt buộc cùng B7 và đối chiếu bảng trong README. Hai solution build 0 warning/0 error, smoke 20/20 sau khi khôi phục PT4. Nếu tái chụp, tiếp tục kiểm tra đúng ca đó và không sửa kết quả trong ảnh.
