# BÁO CÁO THỰC HÀNH BÀI 8: VẬN HÀNH HỆ THỐNG PHÂN TÁN BẰNG DOCKER COMPOSE (OpsDemo và EduSubmit)

- **Họ và tên:** Nguyễn Thị Hồng Nhung
- **MSSV:** `dtc245200413`
- **Lớp:** `CNTT K23E`
- **Học phần:** Phát triển ứng dụng phân tán (PI 8.2 và PI 8.3)
- **Nội dung thực hành:** Chạy nhiều tiến trình, đóng gói dịch vụ, theo dõi trạng thái và xử lý lỗi khi các dịch vụ giao tiếp với nhau.
- **Hạ tầng:** Docker Desktop, Docker Compose và RabbitMQ 3.13.7 với hàng đợi công việc `edusubmit.grading.jobs` và Topic Exchange `edusubmit.submission.events`.
- **Công nghệ:** .NET 10, ASP.NET Core Web API, HttpClient, Polly và SignalR.

---

## Giới thiệu và mục tiêu thực hành

Trong Bài 7, em chạy riêng từng thành phần của EduSubmit để theo dõi quá trình từ lúc sinh viên nộp bài đến khi nhận điểm. Sang Bài 8, em dùng Docker Compose để mô tả cách khởi động các dịch vụ, các cổng kết nối và thứ tự khởi động. Mục tiêu của em là kiểm tra từng dịch vụ có hoạt động đúng hay không và xác định điều gì xảy ra với một yêu cầu khi một phần của hệ thống gặp lỗi.

Em bắt đầu với **OpsDemo**. WebApi nhận yêu cầu từ máy khách rồi gọi BackendWorker qua HTTP. Em chạy hai dịch vụ trực tiếp trên Windows, sau đó chuyển sang hai container để so sánh địa chỉ kết nối. Khi giả lập lỗi HTTP 503, phản hồi chậm và mất phản hồi sau khi tạo task, em dùng log để theo dõi số lần thử lại và kiểm tra vai trò của `Idempotency-Key` trong việc ngăn tạo task trùng.

Với **EduSubmit**, Submission.Api tiếp nhận bài và đưa công việc vào hàng đợi RabbitMQ. Grading.Worker chấm bài rồi phát sự kiện `submission.graded`. Notification.Api nhận sự kiện và gửi điểm qua SignalR đến nhóm đang theo dõi bài nộp. Em lần lượt dừng worker, dừng RabbitMQ và đổi sai địa chỉ kết nối để kiểm tra bài nào còn trong hàng đợi, khi nào máy khách hết thời gian chờ và cách khôi phục hệ thống.

Ở phần mở rộng **BT4**, em thêm Analytics.Worker để đếm số bài đã chấm và tính điểm trung bình. Dịch vụ này nhận sự kiện qua hàng đợi riêng nên có thể thống kê kết quả mà không cần thay đổi Grading.Worker.

[18 ca kiểm thử OpsDemo](OpsDemo/requests.http) · [9 ca kiểm thử EduSubmit](EduSubmitCompose/requests.http) · [Thư mục 14 ảnh minh chứng](anh/)

## 1. Môi trường và lệnh chạy

| Thành phần | Cấu hình trên máy thực hành |
|---|---|
| Máy và công cụ | Windows, PowerShell, VS Code, REST Client |
| .NET SDK | 10.0.401 |
| Docker | Docker Desktop 4.99.0, Docker Engine 29.9.3, Compose v5.7.0 |
| RabbitMQ | 3.13.7, node `rabbit@rmq-dtc245200413` |
| Định danh | Hai tệp `.env` và hai lớp `StudentInfo` dùng cùng mã `dtc245200413`. Mã đầu tiên của mỗi hệ thống là 413 × 100 + 1 = **41301**. |

Các lệnh dưới đây chạy trong PowerShell. Mở VS Code tại thư mục `Bai8`. Trong mỗi tệp `requests.http`, nhấn **Send Request** phía trên ca cần gửi.

### 1.1. OpsDemo chạy trực tiếp

Mở hai terminal tại `Bai8`. Chạy BackendWorker ở terminal thứ nhất.

```powershell
dotnet run --project .\OpsDemo\src\BackendWorker
```

Chạy WebApi ở terminal thứ hai.

```powershell
dotnet run --project .\OpsDemo\src\WebApi
```

Gửi ca 4 trong [OpsDemo/requests.http](OpsDemo/requests.http). WebApi ở cổng 5000 gọi BackendWorker ở cổng 5100. Sau khi kiểm tra, nhấn Ctrl+C ở cả hai terminal để giải phóng cổng trước khi chạy Compose.

### 1.2. OpsDemo chạy bằng Docker Compose

```powershell
cd .\OpsDemo
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
```

Gửi ca 3 để đọc cấu hình. Gửi ca 5 một lần rồi gửi ca 6 để quan sát hai lần thử lại. Nhấn Ctrl+C để dừng theo dõi log. Có thể lọc các lần thử lại và xem danh sách task bằng các lệnh sau.

```powershell
docker compose logs webapi | Select-String "Thu lai lan"
(Invoke-RestMethod http://localhost:5100/api/tasks).tasks | Format-Table
```

Thực hiện PT1 ở mục 3 trước khi chuyển sang EduSubmit. Chạy lệnh sau tại thư mục `OpsDemo`.

```powershell
docker compose down
cd ..\EduSubmitCompose
```

### 1.3. EduSubmit chạy bằng Docker Compose

Trên máy thực hành, container cũ tên `rabbitmq` đã chiếm cổng 5672 và 15672. Em kiểm tra bằng `docker ps --filter "publish=5672"` rồi dừng container cũ bằng `docker stop rabbitmq`. Sau khi tạo lại mạng và container, hai API cùng worker kết nối được với broker.

```powershell
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
```

Máy khách thuộc profile `client`, chỉ chạy khi gọi riêng. Khi hệ thống sẵn sàng, RabbitMQ và hai API có trạng thái `healthy`. Grading.Worker hiện `Up` vì không khai báo health check HTTP.

| Dịch vụ | Địa chỉ trên máy thực hành | Địa chỉ trong mạng Compose |
|---|---|---|
| Submission.Api | http://localhost:5200 | `http://submission-api:8080` |
| Notification.Api | http://localhost:5300 | `http://notification-api:8080` |
| RabbitMQ | `localhost:5672` | `rabbitmq:5672` |
| Trang quản trị RabbitMQ | http://localhost:15672 | `rabbitmq:15672` |

Trong [EduSubmitCompose/requests.http](EduSubmitCompose/requests.http), gửi ca 1–3 để kiểm tra hai API và tên máy. Gửi ca 4 để nộp bài, lấy `submissionId` trả về rồi cập nhật `@id`. Ở lần chạy này, máy khách đã dùng mã 41301 nên em đặt `@id = 41302`. Đợi khoảng 2–3 giây rồi gửi ca 5 để xem điểm. Ca 6 đọc trạng thái tại Submission.Api, ca 7–8 kiểm tra mã không tồn tại và JSON sai. Dành ca 9 cho PT3.

## 2. Kết quả thực hành và ảnh minh chứng

| Ảnh | Thao tác | Kết quả quan sát trên máy |
|---|---|---|
| [B1](anh/B1.png) | Chạy hai tiến trình, gửi `GET /api/status` | HTTP 200, máy `ADMIN-PC`, thời gian xử lý 682 ms. BackendWorker nhận lần gọi đầu tiên. |
| [B2](anh/B2.png) | Chạy OpsDemo bằng Compose, gửi `GET /api/config` | Hai container đều healthy. WebApi chạy trên máy `688fa2a551da`, nhận `runMode=docker-compose` và `backendUrl=http://backendworker:8080`. |
| [B3](anh/B3.png) | Giả lập hai lần HTTP 503 rồi gọi lại API | WebApi chờ 623 ms và 1.183 ms trước hai lượt thử lại. Yêu cầu cuối trả HTTP 200 với `elapsedMs=1947`. |
| [B4](anh/B4.png) | Kiểm tra `docker compose ps` | 4 container đang chạy, 3 healthy. Hai API mở cổng 5200 và 5300, RabbitMQ mở 5672 và 15672. |
| [B5](anh/B5.png) | Nộp bài qua máy khách, kiểm tra Connections | Bài 41301 chuyển từ Processing sang nhận điểm 8 qua SignalR sau 2 giây. RabbitMQ hiện hai kết nối `Grading.Worker-dtc245200413` và `Notification.Api-dtc245200413`. |
| [B6](anh/B6.png) | Gửi ca 4 rồi tra thông báo bằng ca 5 | Ca 4 trả HTTP 202. Ca 5 trả HTTP 200 với `submissionId=41302`, `studentId=dtc245200413`, `score=8` và `status=Graded`. |
| [B7](anh/B7.png) | Chạy thêm Analytics.Worker | Bài 41309 đạt 8 điểm. Analytics ghi nhận 1 bài, trung bình 8,00. Exchange có hai hàng đợi cùng nhận `submission.graded`. |

### Ảnh B1–B3 · OpsDemo

![B1 – Hai tiến trình và phản hồi HTTP 200 của ca 4](anh/B1.png)

![B2 – Hai container healthy và cấu hình gọi backendworker qua mạng Compose](anh/B2.png)

![B3 – Hai lần thử lại sau lỗi 503 và tổng thời gian 1947 ms](anh/B3.png)

### Ảnh B4–B6 · EduSubmit

![B4 – Bốn container EduSubmit và các cổng công bố](anh/B4.png)

![B5 – Máy khách nhận điểm bài 41301 và hai kết nối RabbitMQ](anh/B5.png)

![B6 – Thông báo Graded của bài 41302](anh/B6.png)

## 3. Bảng phá thử PT1–PT4

Em chạy lại PT2 và PT3 sau khi đã thử Analytics.Worker ở B7. Vì vậy, hai lần thử này có mã bài lớn hơn mã 41309 trong ảnh B7.

| Ca | Thao tác | Dự đoán | Kết quả thực tế | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1a | Bật mất phản hồi, gửi POST không có khóa | Khi WebApi gửi lại, backend có thể tạo thêm task. | Job **41301** có hai task **1 và 2**. Ca 13 trả HTTP 201 Created với `elapsedMs=706`. | Backend đã lưu task 1 trước khi trả lỗi giả lập. Lượt gửi lại tạo task 2 vì không có khóa nhận diện yêu cầu cũ. | [PT1a](anh/PT1a.png) |
| PT1b | Bật lại lỗi, gửi POST có khóa | Hai lượt gửi cùng khóa chỉ tạo một task. | Job **41302** chỉ có task **3**. HTTP 200, `replay=true`, 1.274 ms. | Backend tìm thấy khóa đã lưu và trả kết quả của task 3. Tổng số task của cả hai job là 3. | [PT1b](anh/PT1b.png) |
| PT2 | Dừng worker, nộp ba bài, bật lại worker | API vẫn nhận bài, điểm đến muộn. | Máy khách chờ bài 41310 quá 15 giây. Bài 41312 vẫn nhận HTTP 202. RabbitMQ hiện Consumers 0, Ready 3, Unacked 0. Khi worker chạy lại, Consumers lên 1 và Ready giảm về 0. Worker chấm đủ 41310–41312 theo thứ tự. | Đây là lỗi một phần. Broker vẫn chạy và giữ các job trong hàng đợi bền. Máy khách hết hạn chờ không làm mất job. | [PT2a](anh/PT2a.png) · [PT2b](anh/PT2b.png) |
| PT3 | Dừng RabbitMQ, gửi ca 9 và kiểm tra ca 1, sau đó bật lại | Nộp bài thất bại dù API vẫn có thể trả lời health check. | POST trả HTTP 500, nội dung rỗng. Đường dẫn `/health` trả HTTP 200 `Healthy`. Hai API, Grading.Worker và Analytics.Worker vẫn chạy. Sau khi khôi phục, bài mới **41316** nhận 8 điểm qua SignalR. | RabbitMQ là phụ thuộc chung. API còn sống nhưng không gửi được job. Worker và dịch vụ thông báo nhận lại sự kiện sau khi broker hoạt động. | [PT3a](anh/PT3a.png) · [PT3b](anh/PT3b.png) |
| PT4 | Đổi máy chủ RabbitMQ của grading-worker thành localhost | Worker sẽ tìm broker trong chính container của nó và không kết nối được. | Log báo `Connection refused` tại `127.0.0.1:5672`. Worker `Exited (139)`, ba container khác vẫn chạy. | Đổi lại tên service `rabbitmq` rồi tạo lại worker đã khôi phục kết nối. Bài 41309 được chấm sau khi sửa. | [PT4](anh/PT4.png) · [B7](anh/B7.png) |

### PT1 · Thử lại POST khi mất phản hồi

Trong OpsDemo, gửi ca **11 → 12 → 13 → 16** để tắt lỗi cũ, bật `lose-reply` một lần, tạo job không khóa và đọc danh sách task. Tiếp theo, gửi **14 → 15 → 16** với khóa `dtc245200413-bai-01`. Đếm số task theo từng `jobId`.

![PT1a – Hai task cùng job 41301 khi không có khóa](anh/PT1a.png)

![PT1b – Job 41302 chỉ tạo task 3 và trả replay true](anh/PT1b.png)

### PT2 · Tạm dừng dịch vụ chấm bài

Các lệnh từ PT2 trở đi chạy tại `EduSubmitCompose`.

```powershell
docker compose stop grading-worker
docker compose run --rm --no-deps realtime-client
```

Tùy chọn `--no-deps` ngăn Compose bật lại worker khi chạy máy khách. Sau khi máy khách hết thời gian chờ, em gửi ca 4 thêm hai lần và xem hàng đợi `edusubmit.grading.jobs` trên RabbitMQ.

![PT2a – Máy khách hết thời gian chờ và ba job đang đợi](anh/PT2a.png)

```powershell
docker compose start grading-worker
Start-Sleep -Seconds 10
docker compose logs --tail 10 grading-worker
```

| Mã bài | Giờ trong log container | Điểm |
|---|---|---|
| 41310 | 03:31:13 | 8 |
| 41311 | 03:31:15 | 8 |
| 41312 | 03:31:17 | 8 |

![PT2b – Worker xử lý ba bài theo thứ tự, cách nhau hai giây](anh/PT2b.png)

### PT3 · Tạm dừng RabbitMQ

```powershell
docker compose stop rabbitmq
```

Gửi ca 9 trong `requests.http`, sau đó kiểm tra cùng địa chỉ với ca 1 và xem các dịch vụ còn hoạt động.

```powershell
curl.exe -sS -i http://localhost:5200/health | Select-String "HTTP/|Healthy"
docker compose ps --format "table {{.Name}}\t{{.Status}}"
```

![PT3a – POST trả 500 trong khi API vẫn báo Healthy](anh/PT3a.png)

Theo [mã Submission.Api](EduSubmitCompose/src/Submission.Api/Program.cs), API lưu trạng thái `Processing` trước khi gửi job. Nếu gửi thất bại, bản ghi có thể bị kẹt ở trạng thái này vì không có bước tự gửi bù. Phản hồi 500 trong lần thử có `Content-Length: 0`, nên không xác định được mã bài lỗi từ phản hồi đó. Kết quả sau khi bật lại chỉ xác nhận **bài nộp mới** được chấm.

```powershell
docker compose start rabbitmq
Start-Sleep -Seconds 30
docker compose run --rm realtime-client
```

Máy khách nộp bài 41316 lúc 03:34:08 và nhận 8 điểm qua SignalR lúc 03:34:10. Mã 500 còn hiển thị ở khung Response là kết quả của ca 9 trước khi bật lại RabbitMQ.

![PT3b – Bài 41316 nhận điểm 8 sau khi RabbitMQ hoạt động trở lại](anh/PT3b.png)

### PT4 · Dùng sai tên máy chủ

Trong [compose.yaml](EduSubmitCompose/compose.yaml), em tạm đổi duy nhất giá trị `RabbitMq__HostName` của `grading-worker` thành `localhost` rồi kiểm tra trạng thái và log.

```powershell
docker compose up -d
Start-Sleep -Seconds 5
docker compose ps -a
docker compose logs grading-worker | Select-String "Exception|refused"
```

![PT4 – Cấu hình localhost, lỗi kết nối và trạng thái Exited 139](anh/PT4.png)

Sau thử nghiệm, em đã khôi phục `RabbitMq__HostName: rabbitmq`, lưu tệp và chạy lại hệ thống.

```powershell
docker compose up -d
docker compose ps
```

## 4. Trả lời ba câu hỏi

### Câu 1. Image và container khác nhau thế nào?

**Image** là gói chỉ đọc chứa ứng dụng, môi trường chạy và lệnh khởi động. **Container** là một thực thể được tạo từ image, có tên, trạng thái, tiến trình và cấu hình mạng riêng. Từ một image có thể tạo nhiều container.

Trên máy em, image `edusubmit/submission-api:bai8` có ID `909945c2e390` và chiếm 343 MB trên đĩa. Container `edusubmit-dtc245200413-submission-api-1` chạy từ image đó. Ở ảnh B4, container đã chạy 31 giây, báo healthy và chuyển tiếp cổng 5200 của máy vào cổng 8080 bên trong.

**Kết quả `docker images`** — trích các image của Bài 8 sau khi chạy phần Analytics.

```text
IMAGE                                               ID             DISK USAGE   CONTENT SIZE
edusubmit-dtc245200413-analytics-worker:latest       ad09839a78d1   302MB        84.8MB
edusubmit/grading-worker:bai8                        314c20dc31e1   302MB        84.8MB
edusubmit/notification-api:bai8                      5b274f3342b5   343MB        97.9MB
edusubmit/realtime-client:bai8                       26f2f9eafa60   303MB        85MB
edusubmit/submission-api:bai8                        909945c2e390   343MB        97.9MB
opsdemo-dtc245200413-backendworker:latest            7f6a4a85c1ee   342MB        97.7MB
opsdemo-dtc245200413-webapi:latest                   7d5599b8a142   343MB        98.2MB
rabbitmq:3-management                               e582c0bc7766   392MB        118MB
```

**Kết quả `docker compose ps`** — trích các cột chính trong [ảnh B4](anh/B4.png), trước khi bật profile analytics. Cột PORTS được rút gọn theo dạng cổng máy → cổng container.

```text
NAME                                        IMAGE                              STATUS                    PORTS
edusubmit-dtc245200413-grading-worker-1      edusubmit/grading-worker:bai8      Up 31 seconds             -
edusubmit-dtc245200413-notification-api-1    edusubmit/notification-api:bai8    Up 31 seconds (healthy)   5300->8080
edusubmit-dtc245200413-rabbitmq-1            rabbitmq:3-management              Up 43 seconds (healthy)   5672->5672, 15672->15672
edusubmit-dtc245200413-submission-api-1      edusubmit/submission-api:bai8      Up 31 seconds (healthy)   5200->8080
```

Một ví dụ khác là image `edusubmit/realtime-client:bai8` vẫn có trong danh sách image sau khi máy khách nhận điểm. Tùy chọn `--rm` xóa container máy khách khi nó kết thúc, nên lần nộp tiếp theo có thể tạo container mới từ cùng image.

### Câu 2. Vì sao phải đặt RabbitMq__HostName là rabbitmq thay vì localhost?

Khi chạy ứng dụng trực tiếp trên Windows, `localhost:5672` trỏ tới cổng mà RabbitMQ công bố trên máy. Khi Grading.Worker chạy trong container riêng, `localhost` trỏ về chính container worker. Tại đó không có RabbitMQ lắng nghe trên cổng 5672. [Ảnh PT4](anh/PT4.png) cho thấy worker kết nối tới `127.0.0.1:5672`, nhận lỗi `Connection refused` và thoát với mã 139.

Trong mạng Compose, tên service `rabbitmq` được phân giải tới container RabbitMQ. Hai API đọc biến môi trường `RabbitMq__HostName` qua khóa cấu hình `RabbitMq:HostName`. Worker đọc trực tiếp biến môi trường này. Khi cùng dùng giá trị `rabbitmq`, các dịch vụ kết nối được tới `rabbitmq:5672` mà không cần ghi cố định địa chỉ IP.

### Câu 3. Vì sao một job thành hai task ở PT1? Idempotency-Key khắc phục thế nào?

PT1 mô phỏng **lỗi bỏ sót khi gửi phản hồi (send-omission)**. Backend đã tạo task nhưng giả lập mất phản hồi thành công bằng cách trả HTTP 500. WebApi nhận lỗi rồi thử lại POST. Nếu backend không nhận ra đây là yêu cầu cũ, nó sẽ thực hiện công việc thêm lần nữa.

| Trường hợp | Job | Task đã tạo | Tác động của lượt gửi lại |
|---|---|---|---|
| [Không có khóa](anh/PT1a.png) | 41301 | 1 và 2 | Tạo thêm task 2 cho cùng job. |
| [Có khóa](anh/PT1b.png) | 41302 | 3 | Tìm thấy khóa `dtc245200413-bai-01` và trả lại task 3 với `replay=true`. |

Ở trường hợp thứ hai, hai lượt gửi chỉ tạo một task. Đó là tính **lũy đẳng** của thao tác tạo task theo khóa. Bản thực hành lưu các khóa trong RAM nên khả năng nhận diện yêu cầu trùng chỉ duy trì trong vòng đời của tiến trình BackendWorker.

## 5. Bài tập cộng điểm BT4 · Analytics.Worker

[Analytics.Worker](EduSubmitCompose/src/Analytics.Worker/Program.cs) có [Dockerfile riêng](EduSubmitCompose/docker/Analytics.Worker.Dockerfile) và thuộc profile `analytics`. Em khởi động dịch vụ, kiểm tra log đã bắt đầu lắng nghe rồi nộp một bài mới.

```powershell
docker compose --profile analytics up -d --build analytics-worker
docker compose --profile analytics logs --tail 10 analytics-worker
docker compose run --rm realtime-client
docker compose --profile analytics logs --tail 10 analytics-worker
```

Trong RabbitMQ, mục **Exchanges → edusubmit.submission.events → Bindings** có hai hàng đợi cùng dùng routing key `submission.graded`.

| Hàng đợi | Dịch vụ nhận | Công việc |
|---|---|---|
| `edusubmit.notifications.submission-graded` | Notification.Api | Lưu kết quả và gửi điểm cho nhóm SignalR theo mã bài. |
| `edusubmit.analytics.submission-graded` | Analytics.Worker | Đếm bài đã chấm và tính điểm trung bình trong phiên. |

Mỗi hàng đợi nhận một bản sao sự kiện. Vì vậy, Analytics.Worker có thể thống kê điểm mà không lấy mất thông báo của Notification.Api. Trên máy em, bài **41309** được nộp lúc 03:05:10 và nhận điểm lúc 03:05:12 theo log container. Analytics bắt đầu nghe sau các bài trước nên thống kê của phiên này gồm **1 bài, điểm trung bình 8,00**.

```text
[dtc245200413] Analytics: submission 41309, score=8, da cham 1 bai, diem TB=8.00
```

![B7 – Hai binding trên RabbitMQ và thống kê điểm của bài 41309](anh/B7.png)

## 6. Dừng hệ thống

Chạy lệnh sau trong thư mục `EduSubmitCompose` để dừng và xóa các container cùng mạng Compose, bao gồm dịch vụ thống kê. Các image được giữ lại để dùng cho lần chạy sau.

```powershell
docker compose --profile analytics --profile client down
```
