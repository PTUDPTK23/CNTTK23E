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

## Kiểm tra đã chạy

| Bước | Kết quả | Ảnh chụp |
| --- | --- | --- |
| B1 | Hai tiến trình chạy qua `dotnet run`. Ca 4 trả 200, có MSSV và thông tin Backend. | [B1](anh/B1.png) |
| B2 | Hai container `healthy`. Ca 3 trả `runMode=docker-compose` và `backendUrl=http://backendworker:8080`. | [B2](anh/B2.png) |
| B3 | Ca 6 trả 200 sau hai lần Backend trả 503 (2725 ms). Ca 8 vượt timeout lần đầu rồi trả 200 (3875 ms). Ca 10 còn lỗi sau bốn lần gọi và trả 503. | [B3](anh/B3.png) |
| B4 | Bốn container chạy. Ba container có health check đều báo `healthy`. | [B4](anh/B4.png) |
| B5 | Client trong container nhận điểm 8 qua SignalR cho bài `85901`. Tab Connections hiện hai tên kết nối có MSSV. | [B5](anh/B5.png) · [B5_RabbitMQ](anh/B5_RabbitMQ.png) |
| B6 | Ca 5 trả 200, `Graded`, điểm 8 cho bài `85902`. Ca 6 vẫn trả `Processing` theo luồng sự kiện của Bài 7. | [B6](anh/B6.png) |
| O11 | `stop` ghi log dừng êm và thoát 0. `kill` thoát 137. Khi Backend dừng, WebApi vẫn trả 200 ở `/health` và 503 ở `/health/ready`. | [O11](anh/O11.png) |

Cả hai solution build thành công với 0 lỗi và 0 cảnh báo. Đã gửi đủ 18 ca OpsDemo và 9 ca EduSubmit theo thứ tự phù hợp với từng trạng thái. Ảnh minh chứng chụp trực tiếp cửa sổ PowerShell trong lúc chạy bộ kiểm thử. Hai ảnh RabbitMQ chụp trực tiếp các tab Connections và Queues.

## Phá thử

| Ca | Dự đoán ghi trước khi chạy | Kết quả quan sát và giải thích | Ảnh chụp |
| --- | --- | --- | --- |
| PT1 | Backend lưu task rồi trả 500. WebApi thử lại. Không có khóa sẽ có hai task cùng jobId, có khóa chỉ có một task. | Job `85902` tạo task `2` và `3`. Job `85903` chỉ tạo task `4`, lần thử lại trả `replay=true`. Backend mô phỏng lỗi bỏ sót khi gửi. Khóa lũy đẳng giúp Backend trả lại kết quả đã lưu khi WebApi gửi lại POST. | [PT1a](anh/PT1a.png) · [PT1b](anh/PT1b.png) |
| PT2 | Hai API và RabbitMQ vẫn chạy. Client hết giờ chờ điểm, ba job xếp hàng. Khi bật worker, hàng đợi được xử lý lần lượt. | Client hết 15 giây chờ SignalR. RabbitMQ báo Ready=3, Consumers=0. Khi bật lại, worker chấm theo thứ tự `85903`, `85904`, `85905`. Đây là lỗi một phần. Hàng đợi durable và thông điệp persistent giữ các job đã nhận để worker đọc tiếp. | [PT2a](anh/PT2a.png) · [PT2a_RabbitMQ](anh/PT2a_RabbitMQ.png) · [PT2b](anh/PT2b.png) |
| PT3 | API nhận bài thất bại khi không gửi được job, nhưng liveness vẫn trả Healthy. Client nộp bài mới thành công sau khi broker và consumer kết nối lại. | Khi broker dừng, ca 9 trả 500 còn `/health` trả 200 `Healthy`. Hai API vẫn chạy. Bài `85906` còn bản ghi `Processing` trong Submission.Api vì mã Bài 7 tạo bản ghi trước khi publish. Các consumer phục hồi kết nối. Client nộp bài mới `85907` và nhận điểm qua SignalR. | [PT3a](anh/PT3a.png) · [PT3b](anh/PT3b.png) |
| PT4 | `localhost` trỏ về chính container worker nên kết nối RabbitMQ thất bại. Dùng tên service `rabbitmq` để phục hồi. | Worker báo `BrokerUnreachableException` rồi thoát. Bài 7 chạy worker trực tiếp trên máy và RabbitMQ mở cổng 5672 ra máy, nên `localhost` khi đó dùng được. Ca này dùng Compose override tạm để worker nhận `localhost`; chạy lại Compose gốc đưa worker về `Up` với host `rabbitmq`. | [PT4](anh/PT4.png) |

### Lặp lại các ca phá thử

1. **PT1.** Trong OpsDemo, gửi ca 12, 13 rồi 16. Gửi ca 14, 15 rồi 16 để so sánh. Dùng khóa mới ở ca 15 nếu Backend đã lưu khóa của lần chạy trước.
2. **PT2.** Trong EduSubmitCompose, chạy `docker compose stop grading-worker` rồi `docker compose run --rm --no-deps realtime-client`. Sau khi client hết thời gian chờ, gửi ca 4 thêm hai lần và xem hàng `edusubmit.grading.jobs` trong tab Queues. Chạy `docker compose start grading-worker` và `docker compose logs grading-worker` để xem kết quả.
3. **PT3.** Chạy `docker compose stop rabbitmq`, gửi ca 9 và ca 1. Chạy `docker compose start rabbitmq`, đợi broker và consumer phục hồi, rồi chạy client để nộp bài mới.
4. **PT4.** Tạm đặt `RabbitMq__HostName: localhost` cho `grading-worker` bằng Compose override hoặc sửa cấu hình rồi khôi phục. Chạy `docker compose up -d grading-worker`. Xem `docker compose ps -a` và `docker compose logs grading-worker`. Quay về `rabbitmq`, chạy lại lệnh `up` và kiểm tra worker đã kết nối.
