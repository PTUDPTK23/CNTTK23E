# Bài 8 – Vận hành hệ thống phân tán bằng Docker Compose

**Lê Hải Anh · dtc245200851 · CNTT K23E**

Hai hệ thống chạy độc lập. Cả hai lấy bốn số cuối MSSV là 0851 để cấp mã đầu tiên `85101`. Job của OpsDemo và bài nộp của EduSubmit có bộ đếm riêng.

## Chạy lại trên Windows

Cần Docker Desktop chạy Linux containers. Cài .NET 10 SDK nếu chạy trực tiếp. Mở PowerShell tại thư mục `Bai8`. Mỗi thư mục con có tệp `.env` chứa MSSV. Cổng WebApi đổi từ 5000 sang 5018, RabbitMQ từ 5672/15672 sang 5678/15678 để tránh đụng các ứng dụng đang chạy. Các cổng bên trong container giữ nguyên.

### OpsDemo

Mở hai terminal tại `OpsDemo` và chạy mỗi lệnh ở một cửa sổ cho B1. Dừng cả hai bằng Ctrl+C trước khi chuyển sang Compose.

```powershell
dotnet run --project src/BackendWorker
dotnet run --project src/WebApi
```

Từ thư mục `Bai8` chạy các lệnh sau.

```powershell
cd OpsDemo
docker compose up -d --build --wait
docker compose ps
curl.exe -i http://localhost:5018/api/config
docker compose logs -f webapi
```

Dùng REST Client với [18 ca OpsDemo](OpsDemo/requests.http). WebApi gọi backend qua `http://backendworker:8080`. Khi chạy trực tiếp, URL là `http://localhost:5100`. Khi thử riêng trên cổng 5098, ba kết quả lần lượt là appsettings.json, env và cli. Giá trị RunMode trong appsettings.json bị ghi đè bởi DEMO_RunMode, đối số dòng lệnh được nạp cuối nên ưu tiên cao nhất.

| Bước | Quan sát | Ảnh |
|---|---|---|
| B1 | Hai tiến trình trên Windows. Ca 4 trả 200, backend có PID 4196. | ![B1](anh/B1.png) |
| B2 | Hai container healthy. Ca 3 cho thấy runMode là docker-compose. | ![B2](anh/B2.png) |
| B3 | Bật fail hai lần bằng ca 5. Ca 6 thành công sau 2700 ms. Log ghi hai lần chờ 211 và 2380 ms. | ![B3](anh/B3.png) |

Mỗi lần gọi có giới hạn 2 giây, toàn bộ chuỗi 15 giây, tối đa 3 lần thử lại với thời gian chờ tăng theo cấp số nhân và thêm nhiễu. Ca 7–8 làm backend chậm 3 giây một lần, kết quả 200 sau 3144 ms. Ca 9–10 gây lỗi liên tiếp, kết quả 503 sau 4 lần trong 3203 ms. Ca 11 tắt lỗi, ca 17 trả 400 với JSON thiếu, ca 18 tạo job 85103 và trả 201 sau PT1.

Khi dừng backend, WebApi vẫn trả 200 ở `/health`, còn `/health/ready` trả 503 vì không gọi được backend. Lệnh stop gửi SIGTERM, worker ghi log đã xử lý 4 task. Lệnh kill làm backend thoát với mã 137. Task và khóa chống trùng chỉ lưu trong RAM, nên sẽ mất khi tiến trình khởi động lại.

```powershell
docker compose stop backendworker
curl.exe -i http://localhost:5018/health
curl.exe -i http://localhost:5018/health/ready
docker compose logs --tail 8 backendworker
docker compose start backendworker
docker compose kill backendworker
docker compose ps -a
docker compose down
cd ..
```



- PT1: mất phản hồi sau khi lưu sẽ tạo hai task nếu thử lại không có khóa, một task nếu dùng khóa.
- PT2: khi không có worker, ba bài sẽ chờ trong RabbitMQ. Client hết hạn chờ, worker bật lại chấm theo thứ tự.
- PT3: API còn sống nhưng không gửi được job khi mất broker. Khi broker chạy lại, bài mới sẽ được chấm.
- PT4: localhost trỏ vào worker nên worker không kết nối được và thoát sau khi thử lại.
