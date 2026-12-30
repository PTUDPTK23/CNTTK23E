# Bài 8: Vận hành hệ thống phân tán với Docker Compose

| Thông tin | Nội dung |
|---|---|
| Họ và tên | Đàm Văn Việt |
| Mã sinh viên | dtc245200682 |
| Lớp | CNTT K23E |
| Email | dtc245200682@ictu.edu.vn |
| Ngày thực hành | 30/12/2026 |
| Nhánh Git | `bai8-dtc245200682` |

## 1. Nội dung thực hành

Bài thực hành gồm hai hệ thống:

- **OpsDemo:** WebApi gọi BackendWorker qua HTTP; thực hiện cấu hình phân lớp, health check, đóng gói Docker, retry, timeout, Idempotency-Key và dừng tiến trình.
- **EduSubmitCompose:** đưa hệ thống nộp bài ở Bài 7 vào Docker Compose, gồm Submission.Api, Grading.Worker, Notification.Api, máy khách SignalR và RabbitMQ.

Đã thực hiện bốn ca phá thử PT1–PT4 và bài tập mở rộng BT4 với Analytics.Worker. Bản nộp gồm mã nguồn, kết quả kiểm thử, báo cáo và bộ ảnh đã kiểm tra; sử dụng nhánh `bai8-dtc245200682` trên fork `Viet0810/CNTTK23E` để mở Pull Request vào repo lớp.

Tài liệu sử dụng: `Bai8_Van-hanh-Docker-Compose_Bai-giang.pdf` và `Bai8_Huong-dan-lam-bai_SV.pdf`.

## 2. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/
│   ├── src/                 # WebApi, BackendWorker, Shared
│   ├── compose.yaml
│   ├── .env
│   └── requests.http
├── EduSubmitCompose/
│   ├── src/                 # Contracts, API, worker, client, analytics
│   ├── docker/              # Dockerfile cho từng ứng dụng
│   ├── compose.yaml
│   ├── .env
│   └── requests.http
├── anh/                     # 20 ảnh minh chứng, có chú thích trong README
├── evidence/                # Log build, phản hồi HTTP và kết quả kiểm tra
├── verify.py                # Kiểm thử tích hợp theo từng ca
├── final-audit.py            # Kiểm tra bộ tệp và trạng thái hệ thống
└── README.md
```

## 3. Môi trường và cấu hình

Máy đã thực hành sử dụng Windows, .NET SDK **10.0.403**, Docker Engine **29.10.2** và Docker Desktop ở chế độ Linux containers. Cần có Docker Compose; lần build đầu cần Internet để tải gói NuGet. Cài .NET SDK 10 nếu chạy trực tiếp bằng `dotnet run`. Các tệp `.http` được mở bằng tiện ích REST Client của VS Code.

Các image được sử dụng là `mcr.microsoft.com/dotnet/sdk:10.0`, `mcr.microsoft.com/dotnet/aspnet:10.0`, `mcr.microsoft.com/dotnet/runtime:10.0` và `rabbitmq:3-management`.

### Địa chỉ dịch vụ

| Dịch vụ | Truy cập từ máy thật | Địa chỉ trong mạng Compose |
|---|---|---|
| OpsDemo WebApi | http://localhost:5000 | `http://webapi:8080` |
| OpsDemo BackendWorker | http://localhost:5100 | `http://backendworker:8080` |
| Submission.Api | http://localhost:5200 | `http://submission-api:8080` |
| Notification.Api | http://localhost:5300 | `http://notification-api:8080` |
| RabbitMQ AMQP | `localhost:5688` | `rabbitmq:5672` |
| RabbitMQ Management | http://localhost:15688 | `rabbitmq:15672` |

Tài khoản quản trị RabbitMQ dùng trong thực hành: `guest` / `guest`.

Trong `.env` của EduSubmitCompose, `AMQP_PORT=5688` và `MANAGEMENT_PORT=15688` để tránh trùng các cổng 5672/15672 đang được bài khác sử dụng. Các dịch vụ bên trong Compose vẫn kết nối đến `rabbitmq:5672`.

MSSV trong hai tệp `.env` và hai lớp `StudentInfo` đều là **dtc245200682**. Mã job/bài nộp bắt đầu từ `int.Parse("0682") × 100 + 1 = 68201` và tăng theo mỗi yêu cầu.

## 4. Hướng dẫn chạy

Các phần dưới dùng terminal mở tại thư mục **Bai8**. Mỗi nhóm lệnh được thực hiện trong terminal riêng.

### 4.1. OpsDemo bằng hai tiến trình

Terminal 1:

```powershell
cd OpsDemo
dotnet build
dotnet run --project src/BackendWorker
```

Terminal 2:

```powershell
cd OpsDemo
dotnet run --project src/WebApi
```

Gửi `GET http://localhost:5000/api/status` bằng [requests.http](OpsDemo/requests.http). Kết quả thành công có `student`, `webapi`, `elapsedMs` và thông tin Backend. Ảnh [B1](anh/B1.png) ghi nhận hai tiến trình cùng chạy trên máy `LAPTOP-JMIK4SIO`.

Dừng cả hai bằng Ctrl+C trước khi chạy Docker trên cùng cổng.

### 4.2. OpsDemo bằng Docker Compose

```powershell
cd OpsDemo
docker compose up -d --build --wait
docker compose ps
docker compose logs -f webapi
```

Hai container phải ở trạng thái healthy. Gọi `/api/config` sẽ thấy `runMode: docker-compose` và `backendUrl: http://backendworker:8080`.

Tệp [OpsDemo/requests.http](OpsDemo/requests.http) có **20 ca**. Gửi theo thứ tự vì các ca bật lỗi tác động đến yêu cầu tiếp theo. Sau ca 10, dùng ca 11 để tắt lỗi còn lại. Khi lặp ca 15, dùng Idempotency-Key mới nếu muốn tạo một thí nghiệm mới.

### 4.3. EduSubmit và máy khách SignalR

```powershell
cd EduSubmitCompose
docker compose --profile client build
docker compose up -d --wait
docker compose ps
docker compose run --rm realtime-client
```

Lệnh `up` mặc định chạy bốn container: RabbitMQ, Submission.Api, Notification.Api và Grading.Worker. RabbitMQ và hai API có health check. Máy khách thuộc profile `client`, chỉ chạy khi được gọi bằng `run`.

Máy khách kết nối SignalR, nộp bài qua HTTP, đăng ký nhóm `submission:{id}` rồi chờ thông báo tối đa 15 giây. Trong lượt chạy đầu tiên, bài **68201** nhận điểm **8**.

Tệp [EduSubmitCompose/requests.http](EduSubmitCompose/requests.http) có **11 ca**. Sau khi gửi ca 4, lấy `submissionId` trả về để cập nhật `@id`, chờ khoảng 2 giây rồi gửi ca 5. Ảnh [B6](anh/B6.png) ghi nhận HTTP 200, bài `68201`, `studentId: dtc245200682`, `status: Graded`, `score: 8`.

### 4.4. Bài tập mở rộng BT4

Tại thư mục EduSubmitCompose, khi các dịch vụ chính đang chạy:

```powershell
docker compose --profile analytics up -d --build analytics-worker
docker compose run --rm realtime-client
docker compose logs analytics-worker
```

Analytics.Worker dùng hàng đợi `edusubmit.analytics.submission-events`, bind với exchange qua khóa `submission.*`. Dịch vụ nhận sự kiện nộp bài và chấm bài, thống kê số bài đã nhận/chấm. Bài **68209** được ghi nhận với thống kê **nhận 1, chấm 1** trong [B7](anh/B7.png) và [log Analytics](evidence/analytics.log).

Đã thêm Dockerfile và service cho Analytics; Grading.Worker và Notification.Api tiếp tục giao tiếp qua exchange như trước.

### 4.5. Dừng hệ thống

Tại OpsDemo:

```powershell
docker compose down
```

Tại EduSubmitCompose:

```powershell
docker compose --profile client --profile analytics down
```

Các container của bài đã được tắt sau khi lưu kết quả. Named volume `rabbitmq-data` được giữ lại. Dữ liệu job, key, notification và bộ đếm nằm trong RAM của ứng dụng sẽ khởi tạo lại khi tiến trình chạy lại.

## 5. Kiến trúc và luồng xử lý

```mermaid
flowchart LR
  H[requests.http] -->|HTTP JSON| W[WebApi]
  W -->|HTTP + retry + key| B[BackendWorker]
  C[RealtimeClient] -->|HTTP POST| S[Submission.Api]
  S -->|AMQP job| R[RabbitMQ]
  R -->|grading queue| G[Grading.Worker]
  G -->|submission.graded| R
  R -->|notification queue| N[Notification.Api]
  N -->|SignalR| C
  R -->|analytics queue| A[Analytics.Worker]
```

**OpsDemo:** WebApi nhận yêu cầu rồi gọi BackendWorker. Backend có công tắc `fail`, `slow`, `lose-reply` để quan sát lỗi tạm thời, timeout và việc xử lý trùng khi thử lại POST.

**EduSubmit:** Submission.Api cấp ID và đẩy job vào RabbitMQ. Grading.Worker lấy job, chấm sau khoảng 2 giây và phát `submission.graded`. Notification.Api lưu kết quả, gửi SignalR đến đúng nhóm bài nộp. Analytics nhận sự kiện qua hàng đợi riêng.

| Kỹ thuật | Cách sử dụng trong bài |
|---|---|
| Cấu hình phân lớp | appsettings → biến môi trường → biến có tiền tố `DEMO_` → nạp lại đối số dòng lệnh để CLI có ưu tiên cao nhất. |
| Health check | OpsDemo `/health` kiểm tra tiến trình; `/health/ready` gọi Backend bằng client không retry, timeout 2 giây. Health của EduSubmit kiểm tra tiến trình. |
| Dockerfile nhiều giai đoạn | Build/restore/publish bằng image SDK, sau đó chỉ chép kết quả publish vào image aspnet hoặc runtime. |
| Khởi động theo phụ thuộc | `depends_on: service_healthy` chờ phụ thuộc sẵn sàng ở lần khởi động. RabbitMQ dùng `check_port_connectivity`. |
| Retry và timeout | Tối đa 4 lần gọi; backoff tăng dần, jitter, timeout mỗi lần 2 giây, tổng ngân sách 15 giây. |
| Idempotency-Key | WebApi chuyển key cho Backend; Backend lưu và trả lại task cũ khi gặp cùng key. |
| Log có cấu trúc | Ghi MSSV, số lần thử, lý do lỗi, mã job và số task. |
| Dừng êm | Worker thực hiện `StopAsync`, xử lý pending và ghi `Tam biet!`; timeout .NET 8 giây, thời gian chờ Docker 10 giây. |

Queue/exchange được khai báo durable, message persistent và consumer dùng manual ack. Message có thể được giao lại nếu consumer dừng trước ack; bài chưa triển khai loại trùng bền vững cho toàn bộ luồng EduSubmit.

Submission.Api vẫn trả `Processing` sau khi bài đã chấm, vì kết quả đi sang Notification.Api và không đồng bộ ngược lại. Khi không gửi được job, API giữ cách xử lý của Bài 7: xóa bản ghi chưa gửi và trả 503. Do đó PT3 của bài này có kết quả **503/404**, khác ví dụ **500/Processing** trong PDF.

## 6. Kết quả build và kiểm thử

| Kiểm tra | Kết quả ghi nhận | Minh chứng |
|---|---|---|
| Build Release hai solution | 0 warning, 0 error | [OpsDemo](evidence/build-OpsDemo.log), [EduSubmit](evidence/build-EduSubmitCompose.log) |
| Chạy OpsDemo trong Compose | Hai container healthy, cấu hình dùng tên service | [B2](anh/B2.png) |
| Cấu hình phân lớp | Ba lượt lần lượt ra `appsettings.json`, `bien-moi-truong`, `dong-lenh` | [O4](anh/O4.png), [JSON](evidence/config-priority.json) |
| Backend tắt | `/health` 200, `/health/ready` 503; bật lại readiness 200 | [O5](anh/O5.png), [log](evidence/ops-health.log) |
| Backend trả 503 hai lần | HTTP 200 sau retry, `elapsedMs=2726`, có log lần 1 và 2 | [B3](anh/B3.png), [JSON](evidence/B3-response.json) |
| Backend chậm 3 giây một lượt | Timeout 2 giây rồi thử lại thành công; HTTP 200, 2614 ms | [ops.log](evidence/ops.log) |
| Backend lỗi kéo dài | Sau tối đa 4 lần gọi trả 503, 3881 ms | [ops.log](evidence/ops.log) |
| Đầu vào không hợp lệ | Title rỗng, JSON hỏng, mode sai, thiếu answerText: 400; ID không có: 404 | [Ops HTTP](evidence/ops-http-results.json), [Edu HTTP](evidence/edu-http-results.json) |
| EduSubmit và SignalR | Bốn dịch vụ Up, ba healthy; client nhận điểm | [B4](anh/B4.png), [B5](anh/B5.png), [B6](anh/B6.png) |
| Stop và kill | Stop: exit 0, có log dừng êm. Kill: exit 137, không thêm log dừng êm | [O11](anh/O11.png), [log](evidence/shutdown.log) |
| Tài nguyên tại lần đo O11 | Backend 24.12 MiB, WebApi 40.18 MiB | [shutdown.log](evidence/shutdown.log) |

ID, thời gian và hostname container có thể khác ở mỗi lượt chạy. Đồng hồ máy dùng UTC+7; log trong container dùng UTC. Số liệu giữa các lượt chỉ được so sánh cùng ảnh/log tương ứng.

## 7. Bảng phá thử PT1–PT4

Dự đoán được lưu ở commit `96b892b` trước khi chạy các ca phá thử. PT1 được thực hiện trên phiên OpsDemo bắt đầu từ job 68201.

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1a | Bật `lose-reply` một lần, POST không key | Retry tạo hai task do không biết lần đầu đã hoàn tất | Job **68201**, task **#1 và #2**, count **0→2**, HTTP 201 | Phản hồi bị bỏ sót; thử lại POST làm lặp tác dụng đã thực hiện. | ![PT1a](anh/PT1a.png) |
| PT1b | Bật lại `lose-reply`, POST có key | Retry trả task cũ, chỉ thêm một task | Job **68202**, task **#3**, `replay=true`, count **2→3**, HTTP 200 | Cùng key được tra trong store, không tạo thêm task. | ![PT1b](anh/PT1b.png) |
| PT2 | Dừng worker, dùng client `--no-deps`, nộp tổng ba bài rồi bật worker | API vẫn nhận; Ready 3, Consumers 0; bật lại chấm đủ | Bài **68204–68206** nằm chờ; client hết 15 giây. Worker chấm theo thứ tự lúc **02:23:38, 02:23:40, 02:23:42 UTC**, đều score 8 | Đây là lỗi một phần: API/broker/Notification còn hoạt động. Hàng đợi bền giữ job; một consumer xử lý tuần tự. `--no-deps` tránh tự bật worker. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Dừng RabbitMQ, POST và gọi health; bật lại rồi nộp mới | POST 503, health vẫn 200; kết nối đã có tự phục hồi | POST **503 sau 4165 ms**, health **200 sau 5 ms**. Bài **68207** không tồn tại (404); sau phục hồi, bài **68208** nhận score 8 qua SignalR | RabbitMQ là phụ thuộc chung. Health tiến trình không phản ánh khả năng xử lý nghiệp vụ. Worker/subscriber tự recovery; API mở kết nối cho yêu cầu mới. | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| PT4 | Đổi riêng worker sang `localhost`, chạy lại, xem trạng thái/log rồi khôi phục | Worker gọi chính nó, bị từ chối kết nối và thoát | **Exited (139)**, `SocketException (111): Connection refused`; đổi lại `rabbitmq` thì chạy được | localhost là loopback của container worker. Lỗi kết nối đầu chưa được bắt nên tiến trình thoát, khác cơ chế recovery sau kết nối ở PT3. | ![PT4](anh/PT4.png) |

Log theo ca: [PT1a](evidence/pt1a.log), [PT1b](evidence/pt1b.log), [PT2a](evidence/pt2a.log), [PT2b](evidence/pt2b.log), [PT3a](evidence/pt3a.log), [PT3b](evidence/pt3b.log), [PT4](evidence/pt4.log).

Thống kê Management có độ trễ cập nhật. Sau khi xử lý hết, lần kiểm tra cuối ghi nhận **Ready=0, Unacked=0, Consumers=1** trong [final-queue.json](evidence/final-queue.json). Cấu hình worker đã được trả về `RabbitMq__HostName: rabbitmq`.

## 8. Trả lời câu hỏi

### Câu 1. Image và container khác nhau thế nào?

Image là gói chỉ đọc chứa runtime, thư viện và kết quả publish, dùng để tạo container. Container là một phiên chạy của image, có tiến trình, hostname, cấu hình và mạng riêng. Dừng container không làm mất image.

Trong bài có hai image OpsDemo, bốn image EduSubmit bắt buộc và một image Analytics. Image BackendWorker là **342 MB**, WebApi **343 MB**; image console Grading.Worker là **302 MB**. Trong [B3](anh/B3.png), WebApi chạy trên `54e36efd27e0`, Backend trên `de0a2905520e` với PID 1. Khi chạy trực tiếp ở [B1](anh/B1.png), hai tiến trình cùng máy `LAPTOP-JMIK4SIO`, Backend PID 21776.

Kết quả các lệnh `docker images` và `docker compose ps` trên máy được lưu ở [danh sách image](evidence/docker-images.log), [OpsDemo ps](evidence/ps-OpsDemo.log), [EduSubmit ps](evidence/ps-EduSubmitCompose.log), và trích dưới đây. Output `ps` là ảnh chụp trạng thái ở lần ghi log, trước khi tắt hệ thống.

<!-- DOCKER-OUTPUT:START -->

```text
PS D:\ptudpt\bai8> docker images --filter reference=opsdemo-dtc245200682-* --filter reference=edusubmit-dtc245200682/* --format table {{.Repository}}:{{.Tag}}	{{.ID}}	{{.Size}}
REPOSITORY:TAG                                 IMAGE ID       SIZE
opsdemo-dtc245200682-backendworker:latest      d9ac93dc2deb   342MB
edusubmit-dtc245200682/realtime-client:bai8    f1542c4991af   303MB
edusubmit-dtc245200682/submission-api:bai8     34a4ecc4d6db   342MB
edusubmit-dtc245200682/notification-api:bai8   bf6a78beb2bf   342MB
edusubmit-dtc245200682/grading-worker:bai8     14155f49d344   302MB
edusubmit-dtc245200682/analytics-worker:bai8   5f2e33d5b81b   302MB
opsdemo-dtc245200682-webapi:latest             b5f6c67e55dd   343MB
```

```text
PS D:\ptudpt\bai8\OpsDemo> docker compose ps --format table {{.Name}}	{{.Status}}	{{.Ports}}
NAME                                   STATUS                    PORTS
opsdemo-dtc245200682-backendworker-1   Up 53 seconds (healthy)   0.0.0.0:5100->8080/tcp, [::]:5100->8080/tcp
opsdemo-dtc245200682-webapi-1          Up 12 minutes (healthy)   0.0.0.0:5000->8080/tcp, [::]:5000->8080/tcp
```

```text
PS D:\ptudpt\bai8\EduSubmitCompose> docker compose ps --format table {{.Name}}	{{.Status}}	{{.Ports}}
NAME                                        STATUS                    PORTS
edusubmit-dtc245200682-grading-worker-1     Up 14 minutes
edusubmit-dtc245200682-notification-api-1   Up 20 minutes (healthy)   0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200682-rabbitmq-1           Up 15 minutes (healthy)   0.0.0.0:5688->5672/tcp, [::]:5688->5672/tcp, 0.0.0.0:15688->15672/tcp, [::]:15688->15672/tcp
edusubmit-dtc245200682-submission-api-1     Up 20 minutes (healthy)   0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```

<!-- DOCKER-OUTPUT:END -->

### Câu 2. Vì sao phải dùng rabbitmq thay vì localhost trong Compose?

`RabbitMq__HostName` biểu diễn khóa .NET `RabbitMq:HostName`. Trong mạng Compose, tên service `rabbitmq` được DNS nội bộ phân giải sang container broker.

`localhost` trong Grading.Worker trỏ về chính container worker, nơi không có broker ở cổng 5672. PT4 vì vậy báo Connection refused và Exited (139). Ở Bài 7, ứng dụng chạy trực tiếp trên Windows nên localhost trỏ về máy đang mở cổng RabbitMQ, vì thế dùng được. Minh chứng: [PT4](anh/PT4.png) và [log](evidence/pt4.log).

### Câu 3. Một job thành hai task trong PT1 là lỗi gì? Key giải quyết thế nào?

Ở PT1a, Backend thêm task #1 cho **job 68201** rồi trả 500 để mô phỏng mất phản hồi. WebApi thử lại cùng POST, tạo task #2. Đây là lỗi bỏ sót phản hồi dẫn đến thực thi lặp, dù người dùng chỉ gửi một job.

Ở PT1b, **job 68202** có Idempotency-Key. Lần đầu tạo task #3; lần retry nhận cùng key nên Backend trả lại #3 với `replay=true`. Tổng task chỉ tăng từ **2 lên 3**, thay vì tăng thêm hai. Số liệu: [JSON PT1a](evidence/pt1a-result.json), [JSON PT1b](evidence/pt1b-result.json).

Key và kết quả đang nằm trong RAM, nên cơ chế này chỉ có hiệu lực trong phiên tiến trình hiện tại. Muốn giữ lũy đẳng qua restart cần kho lưu bền, thời hạn giữ key và kiểm tra payload khi key được dùng lại.

## 9. Ảnh và bằng chứng

Xem [danh mục 20 ảnh có chú thích](anh/README.md). Bộ bắt buộc gồm B1–B6 và PT1a, PT1b, PT2a, PT2b, PT3a, PT3b, PT4; B7 thể hiện BT4. Các ảnh O1, O4, O5, O7, O11, E3 bổ sung những bước triển khai.

B3 hiện dùng ảnh chụp lại có HTTP 200, `elapsedMs=2726` và hai dòng retry. O4, O11, PT4 có phần hiển thị kết quả đọc/lọc từ transcript đã lưu, được ghi rõ trên màn hình.

Các kiểm tra tệp ảnh và việc xem nội dung ảnh được ghi riêng: [manifest](evidence/screenshot-manifest.json), [biên bản xem ảnh](evidence/image-review.json). Kết quả [audit kỹ thuật](evidence/final-audit.json) không thay thế cho việc xem nội dung từng ảnh.

## 10. Kiểm chứng lại

Python 3 được dùng cho script kiểm thử. Khi hai hệ thống đang chạy, mở terminal tại Bai8 và gọi từng phase:

```powershell
python verify.py ops
python verify.py pt1a
python verify.py pt1b
python verify.py ops-health
python verify.py shutdown
python verify.py edu
python verify.py pt2a
python verify.py pt2b
python verify.py pt3a
python verify.py pt3b
python verify.py pt4
python verify.py analytics
```

Các phase thực hiện thao tác với container và ghi đè log cùng tên trong `evidence/`. ID và độ trễ của phiên mới có thể khác các số đã ghi trong báo cáo. `final-audit.py` có đối chiếu bài thất bại 68207 của phiên đã lưu; cần cập nhật ID tương ứng nếu chạy audit trên phiên khác. Sau khi chụp lại ảnh, cần xem nội dung và cập nhật biên bản ảnh trước khi audit đối chiếu checksum.

PT4 có `finally` khôi phục cấu hình. Nếu ngắt cưỡng bức script trong lúc thử, kiểm tra lại hostname là `rabbitmq` trước khi chạy tiếp.

## 11. Nhật ký và đối chiếu tiêu chí

| Giai đoạn ngày 30/12/2026 | Công việc |
|---|---|
| Chuẩn bị | Đọc hai tài liệu, xác định các bước O1–O11, E1–E7 và PT1–PT4. |
| OpsDemo | Tạo solution, cấu hình, health, fault switch; thêm Dockerfile/Compose, retry/timeout/key. |
| EduSubmit | Chuyển mã Bài 7, thêm health, Dockerfile, profile client và volume broker; chọn cổng không trùng. |
| Trước phá thử | Lưu dự đoán và bộ HTTP ở commit `96b892b`. |
| Kiểm thử | Chạy HTTP, SignalR, PT1–PT4; ghi log và khôi phục các dịch vụ sau lỗi. |
| Mở rộng | Chạy Analytics.Worker, kiểm tra sự kiện bài 68209 và binding riêng. |
| Hoàn thiện | Chạy native, đo ưu tiên cấu hình, so sánh stop/kill, chụp ảnh và kiểm tra nội dung; cập nhật README. |

| Tiêu chí riêng Bài 8 | Điểm tối đa | Đối chiếu |
|---|---:|---|
| Chạy được | 4 | B1–B6; hai Dockerfile OpsDemo, bốn Dockerfile EduSubmit; Compose, health và MSSV khớp. |
| Phá thử có ảnh | 2 | PT1–PT4 có dự đoán, kết quả, giải thích và ảnh tương ứng. |
| Giải thích | 2 | Ba câu mục 8 có số liệu, mã bài/job/task và minh chứng. |
| requests.http | 1 | 20 ca OpsDemo và 11 ca EduSubmit, có đầu vào và mong đợi cho ca thành công/lỗi. |
| Git & PR | 1 | Giữ các commit theo bước; nhánh `bai8-dtc245200682`, Pull Request vào `PTUDPTK23/CNTTK23E:main`. |
| BT4 | Cộng tối đa 0,5 | Analytics có Dockerfile, service, binding và ảnh B7; tổng điểm theo quy định của đề. |

Xem lịch sử hiện tại bằng `git log --oneline` trong repository. Thư mục nộp là `Đàm Văn Việt - dtc245200682/Bai8/`, PR theo tên `Bai8 - dtc245200682 - Đàm Văn Việt`.

Giới hạn còn lại: store ứng dụng và key còn trong RAM; health EduSubmit chỉ là liveness; chưa triển khai BT3 đầy đủ hoặc bảo đảm xử lý đúng một lần qua restart. Sau thực hành đã tắt các container riêng của Bài 8, giữ volume broker: [log dọn phiên](evidence/cleanup.log), [log dừng sau chụp B3](evidence/cleanup-image-fix.log).
