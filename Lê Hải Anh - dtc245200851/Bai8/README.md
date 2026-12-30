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

### EduSubmitCompose

```powershell
cd EduSubmitCompose
docker compose --profile client build
docker compose up -d --wait
docker compose ps
docker compose run --rm realtime-client
```

Mở [RabbitMQ Management](http://localhost:15678) bằng guest/guest trên máy cục bộ. Dùng [9 ca EduSubmit](EduSubmitCompose/requests.http). Sau ca 4, sửa `@id` theo submissionId thực nhận, chờ khoảng 2 giây rồi gửi ca 5. Ca 6 đọc trạng thái tại Submission.Api. API giữ Processing vì kết quả được chuyển qua sự kiện đến Notification.Api. Ca 7 tìm mã không tồn tại, ca 8 gửi JSON sai. Dành ca 9 cho PT3.

| Bước | Kết quả | Ảnh |
|---|---|---|
| B4 | Bốn dịch vụ chạy. RabbitMQ và hai API healthy, Grading.Worker đang chạy. | ![B4](anh/B4.png) |
| B5 | Client kết nối SignalR, nhận Graded và điểm 8 cho 85101. Trang Connections có Notification.Api và Grading.Worker. | ![B5](anh/B5.png) |
| B6 | Ca 4 tạo 85102. Ca 5 trả 200, Graded, điểm 8, studentId dtc245200851. Ca 6 vẫn trả Processing. Ca 7 và 8 lần lượt trả 404 và 400. | ![B6](anh/B6.png) |

## Phá thử

[Dự đoán ban đầu](#dự-đoán-ban-đầu) đã ghi ở commit 2692c5c. Các ảnh được chụp qua nhiều lượt chạy. Mã bài nộp bắt đầu lại từ 85101 khi tạo mới API.

| Ca | Thao tác | Dự đoán | Quan sát | Ảnh | Giải thích |
|---|---|---|---|---|---|
| PT1 | Gửi lần lượt ca 12, 13, 16 rồi 14, 15, 16 trên OpsDemo. | Hai task nếu thiếu khóa, một task nếu có khóa. | 85101 trả 201, task 1 và 2. 85102 trả 200, task 3, replay=true. | ![PT1a](anh/PT1a.png) ![PT1b](anh/PT1b.png) | Backend đã ghi trước khi trả 500. WebApi thử lại POST. Khóa cho phép nhận ra yêu cầu lặp. |
| PT2 | Dừng grading-worker, chạy client với --no-deps, gửi thêm hai lần ca 4, sau đó bật worker. | Ba bài chờ trong queue, client hết thời gian chờ. | Client đợi 15 giây. Ready 3 rồi về 0. Các bài 85103, 85104, 85105 đều nhận 8 điểm. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) | Lỗi một phần. API và RabbitMQ vẫn hoạt động. Queue durable giữ job persistent. Một consumer với prefetch 1 nhận từng bài theo thứ tự. Tham số --no-deps tránh để Compose tự bật lại worker. |
| PT3 | Tắt rabbitmq, gửi ca 9, 1, 6. Bật lại broker và chạy client. | Nộp thất bại, API vẫn sống, bài mới chấm được sau khôi phục. | 85106 trả 503 và lưu Failed. Health vẫn 200. Bài 85107 nhận Graded, điểm 8. | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) | Broker là phụ thuộc chung. Phép thử health chỉ kiểm tra tiến trình API. Kết nối consumer tự phục hồi. API mở kết nối khi gửi bài mới. Bài Failed chưa vào queue nên phải gửi lại. |
| PT4 | Riêng grading-worker đổi hostname thành localhost, tạm tắt restart để quan sát, chạy up -d và kiểm tra ps -a, logs. | Worker thử lại rồi thoát. | Worker thử lại 4 lần, log báo Connection refused và container Exited (139). Sau khi trả lại rabbitmq và restart on-failure, worker hoạt động. | ![PT4](anh/PT4.png) | Mỗi container có localhost riêng. Worker không có RabbitMQ chạy bên trong nó. |

### Dự đoán ban đầu

- PT1: mất phản hồi sau khi lưu sẽ tạo hai task nếu thử lại không có khóa, một task nếu dùng khóa.
- PT2: khi không có worker, ba bài sẽ chờ trong RabbitMQ. Client hết hạn chờ, worker bật lại chấm theo thứ tự.
- PT3: API còn sống nhưng không gửi được job khi mất broker. Khi broker chạy lại, bài mới sẽ được chấm.
- PT4: localhost trỏ vào worker nên worker không kết nối được và thoát sau khi thử lại.

### Lệnh tái hiện trên EduSubmitCompose

```powershell
docker compose stop grading-worker
docker compose run --rm --no-deps realtime-client
# Gửi ca 4 hai lần và xem Queues trên trang quản trị
docker compose start grading-worker
docker compose logs --timestamps grading-worker
docker compose stop rabbitmq
# Gửi ca 9, ca 1 rồi tra mã mới ở ca 6
docker compose ps -a
docker compose start rabbitmq
# Chờ broker healthy và consumer kết nối lại
docker compose run --rm realtime-client
# PT4 thay tạm cấu hình như bảng, đợi các lần thử lại kết thúc
docker compose up -d grading-worker
docker compose ps -a
docker compose logs grading-worker
# Khôi phục hostname rabbitmq và restart on-failure trước khi tiếp tục
docker compose up -d --wait
```

## Bài tập nâng cao

### BT3 – Chờ broker khởi động

Trong lần thử với --no-deps, worker chờ 1166, 2205 rồi 4236 ms trước khi ghi SAN SANG. Grading.Worker được cấu hình thử lại sau 1, 2, 4 và 8 giây cộng thêm 0–249 ms. Sau khi hết lượt, tiến trình thoát lỗi và Docker khởi động lại theo `restart: on-failure`. Submission.Api trả 503 khi không kết nối được RabbitMQ và lưu trạng thái Failed như PT3. Không tự gửi lại các bài đã thất bại.

```powershell
docker compose stop grading-worker rabbitmq
docker compose up -d --no-deps grading-worker
Start-Sleep 5
docker compose start rabbitmq
docker compose logs -f grading-worker
```

![Khởi động worker trước broker](anh/BT3.png)

### BT4 – Analytics.Worker

Với bài 85108, Analytics ghi nhận 1 bài đã nhận, 0 bài đã chấm rồi cập nhật thành 1 bài đã nhận, 1 bài đã chấm. Profile analytics thêm hàng đợi `edusubmit.analytics.submission-events` nhận hai routing key `submission.received` và `submission.graded`. Worker đếm các mã bài khác nhau trong bộ nhớ. Hàng đợi riêng giúp việc thống kê không lấy mất sự kiện của Notification.Api. Bật Analytics trước khi nộp để tạo binding cho cả hai sự kiện.

```powershell
docker compose --profile analytics up -d --build --wait
docker compose run --rm realtime-client
docker compose logs analytics-worker
docker compose --profile analytics down
```

![B7 – Analytics nhận hai sự kiện](anh/B7.png)

## Ba câu giải thích

### 1. Image khác container thế nào?

Image chứa các lớp tệp và cấu hình để khởi chạy chương trình. Container là một phiên bản đang hoặc đã chạy của image với tiến trình, mạng và lớp ghi riêng. Ví dụ, WebApi dùng image d4630c775dc0, còn máy trả về trong ca 3 là container 752f1fb0ffd5. Dừng hay xóa container không xóa image.

Kết quả `docker images --format "{{.Repository}}:{{.Tag}}  {{.ID}}  {{.Size}}"` lọc hai image OpsDemo và `docker compose ps` lúc chạy B2.

```text
opsdemo-dtc245200851-webapi:latest  d4630c775dc0  343MB
opsdemo-dtc245200851-backendworker:latest  a6d66396932a  342MB

NAME                                   IMAGE                                COMMAND                  SERVICE         CREATED              STATUS                        PORTS
opsdemo-dtc245200851-backendworker-1   opsdemo-dtc245200851-backendworker   "dotnet BackendWorke…"   backendworker   About a minute ago   Up About a minute (healthy)   127.0.0.1:5100->8080/tcp
opsdemo-dtc245200851-webapi-1          opsdemo-dtc245200851-webapi          "dotnet WebApi.dll"      webapi          About a minute ago   Up About a minute (healthy)   127.0.0.1:5018->8080/tcp
```

### 2. Vì sao dùng rabbitmq thay cho localhost?

Trong Bài 7 tiến trình chạy trên Windows nên localhost trỏ về máy có cổng broker được công bố. Trong [PT4](anh/PT4.png), localhost của worker trỏ về chính container worker. Compose cung cấp DNS nội bộ để tên dịch vụ rabbitmq phân giải tới container broker. Biến `RabbitMq__HostName` tương ứng khóa cấu hình `RabbitMq:HostName`. Worker dùng cổng nội bộ 5672, còn 5678 chỉ dành cho máy chủ.

### 3. Vì sao một job sinh hai task?

Đây là lỗi bỏ sót phản hồi, được mô phỏng bằng HTTP 500 sau khi backend đã lưu task. WebApi không biết thao tác đã hoàn tất nên thử lại POST. Job 85101 sinh task 1 và 2. Với job 85102, backend lưu kết quả theo khóa dtc245200851-bai-01 trong cùng khóa đồng bộ với thao tác tạo task. Lần gửi lại trả task 3 với replay=true, không thêm task thứ tư. Tính lũy đẳng này chỉ có hiệu lực khi giữ nguyên khóa và kho dữ liệu còn tồn tại.
