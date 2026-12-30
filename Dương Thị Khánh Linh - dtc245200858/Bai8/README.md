# Bài 8 – Vận hành ứng dụng phân tán

**Sinh viên:** Dương Thị Khánh Linh · **MSSV:** `dtc245200858` · **4 số cuối:** `0858`

Bài làm gồm OpsDemo (cấu hình theo lớp, Dockerfile nhiều giai đoạn, health check, retry và idempotency) và EduSubmitCompose (đóng gói các dịch vụ Bài 7, RabbitMQ, SignalR và các bài thử lỗi).

## Chạy nhanh

Yêu cầu Docker Desktop đang chạy và .NET 10 SDK.

```powershell
cd OpsDemo
dotnet build
docker compose up -d --build
docker compose ps
```

Sau khi quan sát OpsDemo, dừng riêng nhóm đó rồi chạy EduSubmit:

```powershell
docker compose down
cd ..\EduSubmitCompose
dotnet build src\Submission.Api\Submission.Api.csproj
dotnet build src\Notification.Api\Notification.Api.csproj
dotnet build src\Grading.Worker\Grading.Worker.csproj
dotnet build src\Submission.RealtimeClient\Submission.RealtimeClient.csproj
docker compose up -d --build
docker compose ps
docker compose run --rm realtime-client
```

RabbitMQ management của EduSubmit mở tại `http://localhost:15673` (`guest`/`guest`). Cổng 15673 được dùng vì RabbitMQ Bài 6 đang chiếm 15672. Các dịch vụ trong Compose vẫn kết nối nội bộ qua `rabbitmq:5672`.

## OpsDemo

`StudentInfo.cs` và `.env` cùng dùng MSSV `dtc245200858`. Khi chạy bằng Compose, WebApi gọi `http://backendworker:8080`; từ tiến trình host, URL mặc định là `http://localhost:5100`. Cấu hình được đọc theo thứ tự appsettings, biến `DEMO_`, rồi đối số dòng lệnh. Retry có tối đa 3 lần, 2 giây mỗi lượt và tổng 15 giây.

Các thao tác nằm trong `OpsDemo/requests.http`. Để chạy PT1, đặt fault `lose-reply` về `count: 1`, gửi POST `/api/jobs` không có khóa rồi xem `/api/tasks`: cùng job xuất hiện hai task. Lặp lại với header `Idempotency-Key: dtc245200858-bai-01`; BackendWorker trả lại kết quả cũ và không tạo task thứ hai.

## EduSubmitCompose

Thư mục `src/` bắt nguồn từ Bài 7 và nằm riêng trong bài Bài 8. Compose khởi động RabbitMQ, Submission.Api, Notification.Api và Grading.Worker; realtime-client chạy theo profile bằng `docker compose run --rm realtime-client`. Hai API có health check HTTP, worker không mở cổng. Các ca HTTP được liệt kê trong `EduSubmitCompose/requests.http`.

### Bài thử lỗi

| Ca | Dự đoán trước khi chạy | Kết quả quan sát | Giải thích | Ảnh |
|---|---|---|---|---|
| PT1a | Backend xử lý task nhưng mất phản hồi; retry POST không khóa sẽ tạo trùng. | Hai task mang cùng job ID. | Lỗi mất phản hồi khiến client không biết thao tác đã thành công; POST không tự an toàn khi retry. | ![PT1a](anh/PT1a.png) |
| PT1b | Khóa idempotency sẽ làm lần retry nhận lại kết quả đã lưu. | Một task, phản hồi retry có `replay: true`. | Backend lưu kết quả gắn với khóa trước khi phản hồi bị mất. | ![PT1b](anh/PT1b.png) |
| PT2 | Tắt worker rồi gửi ba bài thì API vẫn nhận, còn job đợi trong hàng bền vững. | API tiếp tục 202; hàng có 3 Ready, 0 Consumers; worker xử lý đúng thứ tự sau khi bật lại. | Hàng đợi tách thời điểm nhận bài khỏi thời điểm chấm. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Tắt RabbitMQ làm endpoint nộp bài lỗi, nhưng process API vẫn sống. | `/health` còn 200; submit trả 500; sau khi broker lên, bài mới nhận điểm qua SignalR. | `/health` chỉ đo process, không đo sẵn sàng phụ thuộc. RabbitMQ.Client phục hồi kết nối nền sau khi broker lên. | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| PT4 | Đặt hostname worker thành `localhost` sẽ khiến worker gọi chính container của nó. | Worker không kết nối được `127.0.0.1:5672` và thoát mã 139. | Container phải dùng DNS service `rabbitmq`, không dùng localhost. | ![PT4](anh/PT4.png) |

## Ảnh minh chứng

Ảnh được lưu trong `anh/`: [B1](anh/B1.png), [B2](anh/B2.png), [B3](anh/B3.png), [B4](anh/B4.png), [B5](anh/B5.png), [B6](anh/B6.png). Mỗi ảnh ghi lại lệnh và phản hồi từ lần chạy dịch vụ tương ứng.

## Khôi phục kết nối

PT3 xác nhận RabbitMQ.Client tự khôi phục kết nối của worker và Notification.Api sau khi RabbitMQ khởi động lại. Bài nộp lúc broker dừng trả lỗi; các bài gửi sau khi broker lên được xử lý và gửi SignalR.
