# Bài 8 – Vận hành hệ thống phân tán

**Phạm Văn Dương · DTC245200859**

## Chạy dự án

Cần .NET 10 và Docker Desktop với Linux containers. Dùng REST Client trong VS Code để gửi từng ca trong hai tệp `requests.http`.

Trong `OpsDemo`, chạy hai lệnh sau ở hai terminal để thử trên máy. Backend dùng cổng 5100, WebApi dùng cổng 5000.

```powershell
dotnet run --project src/BackendWorker
dotnet run --project src/WebApi
```

Dừng hai tiến trình trước khi chạy cùng dự án bằng Compose.

```powershell
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
```

Trong `EduSubmitCompose`, build bốn image và chạy hệ thống.

```powershell
docker compose --profile client build
docker compose up -d --wait
docker compose ps
docker compose run --rm realtime-client
```

Mở trang quản trị RabbitMQ ở http://localhost:15672 với `guest` / `guest`. Khi hoàn tất, dùng `docker compose down` tại thư mục của mỗi hệ thống.

## Giải thích và quan sát

- **Cấu hình phân lớp.** `appsettings.json` đặt giá trị mặc định. Cấu hình môi trường và biến môi trường có thể ghi đè. WebApi đọc thêm các biến có tiền tố `DEMO_` rồi nạp lại đối số dòng lệnh để đối số vẫn có ưu tiên cao nhất. `GET /api/config` trả cấu hình thực tế.
- **Health check.** `/health` báo web server còn trả lời. `/health/ready` của WebApi gọi thêm `/health` của Backend đúng một lần với timeout hai giây. Các API EduSubmit chỉ dùng kiểm tra liveness. Compose chờ RabbitMQ nhận kết nối trên các cổng trước khi khởi động các dịch vụ phụ thuộc.
- **Timeout và retry.** Timeout mỗi lượt là 2 giây, toàn bộ yêu cầu tối đa 15 giây. Tối đa ba lần thử lại với exponential backoff và jitter. Log ghi số lần thử, độ trễ và nguyên nhân. Cùng chính sách được dùng cho POST để quan sát lỗi mất phản hồi.
- **Tính lũy đẳng.** Backend lưu kết quả theo `Idempotency-Key` trong bộ nhớ, đồng bộ thao tác kiểm tra khóa và tạo task. Gọi lại cùng khóa nhận kết quả với mã job và mã task ban đầu. Dữ liệu demo được tạo lại khi Backend khởi động.
- **Container và mạng.** Dockerfile build bằng SDK rồi chuyển sản phẩm publish sang image runtime. Các container gọi nhau bằng tên service và cổng nội bộ, ví dụ `http://backendworker:8080`. Các cổng của máy chỉ bind vào loopback để chạy bài thực hành. Client thuộc profile `client`, chạy theo yêu cầu.
- **Dừng êm.** Compose gửi SIGTERM qua `stop`. Worker dừng vòng lặp, xử lý nốt task đang chờ và ghi log trước khi thoát. `kill` dùng SIGKILL, bỏ qua quy trình dừng của ứng dụng.

## Phá thử

| Ca | Dự đoán ghi trước khi chạy | Kết quả quan sát | Ảnh |
| --- | --- | --- | --- |
| PT1 | Backend lưu task rồi trả 500. WebApi thử lại. Không có khóa sẽ có hai task cùng jobId, có khóa chỉ có một task. | Chờ chạy kiểm thử. | |
| PT2 | Hai API và RabbitMQ vẫn chạy. Client hết giờ chờ điểm, ba job xếp hàng. Khi bật worker, hàng đợi được xử lý lần lượt. | Chờ chạy kiểm thử. | |
| PT3 | API nhận bài thất bại khi không gửi được job, nhưng liveness vẫn trả Healthy. Client nộp bài mới thành công sau khi broker và consumer kết nối lại. | Chờ chạy kiểm thử. | |
| PT4 | `localhost` trỏ về chính container worker nên kết nối RabbitMQ thất bại. Dùng tên service `rabbitmq` để phục hồi. | Chờ chạy kiểm thử. | |
