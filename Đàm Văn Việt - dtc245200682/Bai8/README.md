# Bài 8 — Vận hành hệ thống phân tán bằng Docker Compose

**Đàm Văn Việt — dtc245200682 — CNTT K23E**
Email/Git: `dtc245200682@ictu.edu.vn` · Nhánh cục bộ: `bai8-dtc245200682`.

Đã triển khai OpsDemo, EduSubmitCompose, PT1–PT4 và BT4 Analytics.Worker, build và chạy kiểm chứng trên máy, lưu ảnh màn hình thật. **Chưa push hoặc tạo PR theo yêu cầu của sinh viên.** Tài liệu đã đọc: hai PDF bài giảng và hướng dẫn trong thư mục này. Chưa được cung cấp riêng `README-mau_Bai8.md`; báo cáo bám nội dung và thang riêng Bài 8 (4/2/2/1/1) trong hai PDF.

## 1. Cấu trúc và điều kiện chạy

```text
Bai8/
├── OpsDemo/                 # 2 project, Shared, 2 Dockerfile, compose, .env, requests.http
├── EduSubmitCompose/        # contracts, 2 API, worker, client, Analytics
│   ├── docker/              # 4 Dockerfile bắt buộc + 1 BT4
│   └── compose.yaml         # RabbitMQ, 3 dịch vụ, profile client/analytics
├── anh/                     # B1–B7, PT1a–PT4, ảnh bước bổ sung
├── evidence/                # transcript, JSON kết quả, log build, bảng kiểm cuối
├── verify.py                # kiểm thử tích hợp có assertion
├── final-audit.py            # build và rà soát bàn giao
└── README.md
```

Máy kiểm chứng: Windows, .NET SDK **10.0.403**, Docker Engine **29.10.2**, Docker Desktop chạy Linux containers. Chạy bằng Docker cần Docker Desktop + Compose; chạy trực tiếp cần .NET SDK 10. Lần build đầu cần Internet để restore NuGet. VS Code + REST Client để gửi HTTP. Python 3 dùng cho các script kiểm chứng; Playwright + Edge chỉ cần cho script mở UI minh chứng, không cần cho ứng dụng.

Image: `mcr.microsoft.com/dotnet/sdk:10.0`, `aspnet:10.0`, `runtime:10.0`, `rabbitmq:3-management`. Hai `.env` và hai `StudentInfo` cùng dùng **dtc245200682**. Bốn số cuối MSSV là `0682`, ID bắt đầu `682 × 100 + 1 = 68201`.

| Thành phần | Địa chỉ máy thật | Địa chỉ trong Compose |
|---|---|---|
| Ops WebApi | http://localhost:5000 | http://webapi:8080 |
| Ops BackendWorker | http://localhost:5100 | http://backendworker:8080 |
| Submission.Api | http://localhost:5200 | http://submission-api:8080 |
| Notification.Api/SignalR | http://localhost:5300 | http://notification-api:8080 |
| RabbitMQ AMQP | localhost:5688 | rabbitmq:5672 |
| RabbitMQ Management | http://localhost:15688, guest/guest | rabbitmq:15672 |

Máy có bài khác giữ cổng 5672/15672 nên `.env` chọn **AMQP_PORT=5688, MANAGEMENT_PORT=15688**; không dừng/xóa container bài khác. Có thể đổi hai biến về cổng mặc định trên máy trống cổng; nội bộ vẫn dùng `rabbitmq:5672`. Script kiểm chứng dùng cổng quản trị 15688, cần sửa tương ứng nếu đổi.

## 2. Lệnh chạy

### OpsDemo hai tiến trình

Đứng trong `Bai8/OpsDemo`, build rồi chạy Backend ở terminal 1 và WebApi ở terminal 2:

```powershell
dotnet build
dotnet run --project src/BackendWorker
```

```powershell
dotnet run --project src/WebApi
```

Gửi `GET http://localhost:5000/api/status`. [B1](anh/B1.png) cho HTTP 200, MSSV đúng, cả hai tiến trình cùng hostname `LAPTOP-JMIK4SIO`. Ctrl+C hai tiến trình trước khi chuyển sang Docker cùng cổng.

### OpsDemo Docker Compose

```powershell
cd D:\ptudpt\bai8\OpsDemo
docker compose up -d --build --wait
docker compose ps
docker compose logs -f webapi
```

Gửi [requests.http OpsDemo](OpsDemo/requests.http) theo thứ tự; sau ca 10 gửi ca 11 để xóa lượt lỗi còn lại. Ca 15 dùng key mới nếu lặp thí nghiệm. `--build` bảo đảm dùng mã mới. `stop/start` chạy lại tiến trình nên store/key trong RAM khởi tạo lại.

### EduSubmit Compose và máy khách

```powershell
cd D:\ptudpt\bai8\EduSubmitCompose
docker compose --profile client build
docker compose up -d --wait
docker compose ps
docker compose run --rm realtime-client
```

Mặc định có RabbitMQ, Submission.Api, Notification.Api, Grading.Worker; máy khách thuộc profile client, chạy riêng bằng `run`. `command` truyền URL bằng tên service. Client kết nối SignalR, POST bài, vào nhóm `submission:{id}`, chờ tối đa 15 giây. Phiên thực tế đầu tiên nhận điểm bài **68201**, score **8**. [B5](anh/B5.png) là lượt client tiếp theo trên cùng phiên API, kèm Connections có MSSV/node broker.

Mở [requests.http EduSubmit](EduSubmitCompose/requests.http). Gửi ca 4, lấy ID phản hồi để sửa `@id`, chờ khoảng 2 giây rồi gửi ca 5. [B6](anh/B6.png) là **VS Code REST Client gửi request thật**, HTTP 200, bài **68201**, `studentId=dtc245200682`, `status=Graded`, score 8. Bài HTTP tiếp theo **68202** cũng chấm được.

### BT4 Analytics.Worker

```powershell
docker compose --profile analytics up -d --build analytics-worker
docker compose run --rm realtime-client
docker compose logs analytics-worker
```

Analytics dùng queue riêng `edusubmit.analytics.submission-events`, bind `submission.*`, nhận received và graded. Bài **68209** có thống kê nhận 1/chấm 1; exchange có hai binding độc lập analytics `submission.*` và notifications `submission.graded`. [B7](anh/B7.png), [log](evidence/analytics.log). Thêm Dockerfile/service Analytics, không sửa worker hoặc Notification.Api để nối trực tiếp với Analytics. Bộ đếm kế thừa BT1 Bài 7 đếm bài nhận/chấm, không tính điểm trung bình.

### Dừng

Trong từng thư mục chạy `docker compose down`. EduSubmit có named volume `rabbitmq-data`, down thông thường giữ dữ liệu broker; không cần `down -v`. Volume này không giữ các store .NET trong RAM.

## 3. Kiến trúc, giao thức và kỹ thuật

```mermaid
flowchart LR
  R[requests.http] -->|HTTP JSON| W[WebApi]
  W -->|HTTP retry + Idempotency-Key| B[BackendWorker]
  C[RealtimeClient] -->|HTTP POST| S[Submission.Api]
  S -->|AMQP job| Q[RabbitMQ]
  Q -->|queue| G[Grading.Worker]
  G -->|submission.graded| Q
  Q -->|notification queue| N[Notification.Api]
  N -->|SignalR/WebSocket| C
  Q -->|analytics queue| A[Analytics.Worker]
```

| Kỹ thuật | Triển khai |
|---|---|
| Cấu hình phân lớp | appsettings → environment → `DEMO_` environment → nạp lại command line. [Ba phép đo](evidence/config-priority.json): `appsettings.json`, `bien-moi-truong`, `dong-lenh`. |
| Liveness/readiness | Ops `/health` hỏi tiến trình; `/health/ready` gọi Backend bằng client không retry, timeout 2s. Hai API EduSubmit có health nông theo đề. |
| Dockerfile | SDK stage restore/publish; runtime stage dùng aspnet cho API, runtime cho console. Chép csproj/shared trước để cache restore. Health dùng `dotnet API.dll --health` vì không có curl. |
| Compose | `.env` MSSV, DNS tên service, mapping cổng, `depends_on: service_healthy`; chỉ chờ lần khởi động, không bảo đảm phụ thuộc luôn sống. |
| RabbitMQ health | `check_port_connectivity` xác nhận cổng nhận kết nối, thay vì ping tiến trình đơn thuần. |
| Retry | StandardResilienceHandler: 1 lần đầu + tối đa 3 retry, exponential backoff cơ sở 1s + jitter, attempt 2s, tổng 15s. HttpClient không đặt timeout ngắn cắt ngang chuỗi. Structured log có lần, lý do và độ trễ. |
| Lũy đẳng | WebApi chuyển key sang Backend; lookup/thêm task cùng khóa đồng bộ, replay trả kết quả cũ. Retry POST không khóa được giữ chủ đích cho PT1. |
| Dừng êm | Worker StopAsync xử lý pending, log `Tam biet!`; .NET ShutdownTimeout 8s, grace Docker 10s. SIGKILL không gọi StopAsync. |

EduSubmit: POST → API cấp ID/publish job → worker chấm sau khoảng 2s/publish event → Notification lưu thông báo và gửi SignalR đúng nhóm. Queue/exchange durable, message persistent, manual ack. Message có thể được giao lại khi consumer chết trước ack; chưa loại trùng bền vững mọi tác dụng phụ của EduSubmit.

API gốc vẫn trả **Processing** khi đã chấm vì kết quả đi sang Notification.Api, không đồng bộ ngược, đúng thiết kế Bài 7. JSON/đầu vào lỗi trả 400, ID không có trả 404. Bản Bài 7 của sinh viên đã bắt lỗi publish, xóa bản ghi chưa gửi và trả **503**; Bài 8 giữ hành vi đó. Vì vậy **PT3 là 503/404, khác mẫu PDF 500/Processing**. Không nhận đây là BT3 đầy đủ: chưa có retry kết nối đầu/backoff/restart và trạng thái Failed.

## 4. Phá thử: dự đoán trước, kết quả và giải thích

Dự đoán được ghi ở commit **96b892b trước khi chạy PT**. PT1 chạy lại để chụp toàn màn hình sau bổ sung validation; job vẫn 68201/68202 trên phiên mới. Các log/JSON PT1 là lần chụp cuối, không dùng kết quả mẫu PDF.

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1a | lose-reply ×1, POST không key | Backend làm xong rồi trả 500; retry tạo hai task | HTTP 201, job **68201**, task **#1 và #2**, count **0→2** | Mất phản hồi là lỗi bỏ sót chiều trả lời, 500 mô phỏng mất phản hồi. Retry không biết lần trước đã xử lý nên lặp tác dụng. | ![PT1a](anh/PT1a.png) |
| PT1b | lose-reply ×1, POST có key | Chỉ thêm một task, retry trả kết quả cũ | HTTP 200, job **68202**, task **#3**, **replay=true**, count **2→3** | Cùng key trả task đã lưu, không thêm task; lũy đẳng trong phạm vi store hiện tại. | ![PT1b](anh/PT1b.png) |
| PT2 | Stop worker, client `--no-deps`, nộp thêm 2, start | API 202, Ready 3/Consumers 0, bật lại chấm đủ theo thứ tự | **68204–68206** nằm chờ; client quá 15s. Chấm lần lượt **02:23:38, 02:23:40, 02:23:42 UTC**, score 8 | Lỗi một phần, các dịch vụ khác còn chạy. Durable queue/persistent messages giữ job. Một consumer xử lý tuần tự cho thứ tự đã quan sát. `--no-deps` ngăn tự bật worker. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Stop RabbitMQ, POST + health, start, nộp mới | POST 503 nhưng health 200; kết nối đã có tự recovery | POST **503/4165ms**, health **200/5ms**; bài **68207 không tồn tại (404)**. Phục hồi: bài **68208** nhận SignalR score 8 | Broker là phụ thuộc chung; health nông không kiểm tra nghiệp vụ. Worker/subscriber tự khôi phục kết nối đã tạo; API mở kết nối cho request mới. Không restart dịch vụ .NET. | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| PT4 | Đổi riêng worker sang localhost, up, ps/log, khôi phục | Worker tự gọi mình, connection refused và thoát | **Exited (139)**, **SocketException (111): Connection refused**. Đã trả về rabbitmq và worker chạy lại | localhost là loopback container worker. Kết nối lần đầu lỗi chưa được bắt nên tiến trình thoát; PT3 lỗi sau kết nối nên thư viện recovery. | ![PT4](anh/PT4.png) |

Transcript: [PT1a](evidence/pt1a.log), [PT1b](evidence/pt1b.log), [PT2a](evidence/pt2a.log), [PT2b](evidence/pt2b.log), [PT3a](evidence/pt3a.log), [PT3b](evidence/pt3b.log), [PT4](evidence/pt4.log). Desktop UTC+7, container UTC, lệch 7 giờ. Management cập nhật theo chu kỳ nên Unacked ở mẫu trung gian có thể chậm hơn log chấm; [final-queue.json](evidence/final-queue.json) xác nhận cuối cùng Ready=0, Unacked=0, Consumers=1.

## 5. Ba câu giải thích

**1. Image và container khác nhau thế nào?** Image là gói chỉ đọc chứa runtime/kết quả publish; container là một phiên chạy image, có tiến trình/hostname/mạng/cấu hình riêng. Dừng container không xóa image. Có 2 image Ops và 4 image Edu bắt buộc, thêm 1 image Analytics; RabbitMQ dùng image có sẵn. Output `docker images` và `docker compose ps` trên máy được dán ở phụ lục cuối, bản đầy đủ ở [images](evidence/docker-images.log), [ps Ops](evidence/ps-OpsDemo.log), [ps Edu](evidence/ps-EduSubmitCompose.log). Trong B3, WebApi **54e36efd27e0**, Backend **de0a2905520e**, Backend PID **1**; B1 cả hai hostname **LAPTOP-JMIK4SIO**, Backend PID **21776**. SDK khoảng 1,3GB, image API runtime khoảng 340MB; dung lượng cụ thể có trong output thực tế.

**2. Vì sao RabbitMq__HostName phải là rabbitmq, không phải localhost?** Dấu `__` biểu diễn khóa .NET `RabbitMq:HostName`. DNS Compose dịch `rabbitmq` sang broker. localhost của worker là chính worker, không có broker tại 127.0.0.1:5672, nên PT4 Connection refused, Exited (139). Bài 7 chạy trực tiếp .NET trên Windows, localhost trỏ về máy đang publish cổng broker nên dùng được. Xem [PT4](anh/PT4.png), [log](evidence/pt4.log); cấu hình cuối đã khôi phục rabbitmq.

**3. PT1: một job thành hai task là lỗi gì, key sửa thế nào?** Backend thêm task #1 cho **job 68201** rồi mô phỏng mất phản hồi; retry POST thêm #2 cho cùng job, count từ **0→2**. Đây là thực thi lặp do retry sau lỗi bỏ sót phản hồi, dù người dùng chỉ gửi một job. **Job 68202** có key: lần đầu thêm #3, retry trả đúng #3 với **replay=true**, count **2→3**. [JSON PT1a](evidence/pt1a-result.json), [JSON PT1b](evidence/pt1b-result.json) chứa số liệu thật. Store/key trong RAM mất khi restart; triển khai thật cần lưu bền, thời hạn giữ key và kiểm tra payload khi tái sử dụng key.

## 6. Kết quả kiểm thử

| Nhóm | Kết quả thật | Bằng chứng |
|---|---|---|
| Build hai solution | 0 warning, 0 error | [Ops](evidence/build-OpsDemo.log), [Edu](evidence/build-EduSubmitCompose.log) |
| Docker Ops | Build 2 image, 2 container healthy | [build](evidence/compose-build-ops.log), [B2](anh/B2.png) |
| Ưu tiên cấu hình | Đúng cả ba lần appsettings/env/CLI | [JSON](evidence/config-priority.json), [O4](anh/O4.png) |
| Liveness/readiness | Backend tắt: health 200, ready 503; bật lại ready 200 | [log](evidence/ops-health.log), [O5](anh/O5.png) |
| Retry 503 ×2 | HTTP 200, **elapsedMs=2726** ở B3, log retry 1/2 | [B3](anh/B3.png), [JSON](evidence/B3-response.json) |
| Chậm 3s một lượt | Attempt timeout 2s, retry thành công, HTTP 200/2614ms | [ops.log](evidence/ops.log) |
| Lỗi kéo dài | Tối đa 4 attempt rồi 503/3881ms | [ops.log](evidence/ops.log) |
| Validation | title rỗng, JSON hỏng, mode sai → 400; Edu thiếu answerText → 400, không có ID → 404 | [Ops](evidence/ops-http-results.json), [Edu](evidence/edu-http-results.json) |
| Edu E5–E7 | 4 dịch vụ Up, 3 healthy; 68201/68202 score 8; SignalR thật | [B4](anh/B4.png), [B5](anh/B5.png), [B6](anh/B6.png), [log](evidence/edu.log) |
| Stop/kill | Stop exit **0**, có Tam biet; kill exit **137**, không thêm log dừng êm | [shutdown](evidence/shutdown.log), [O11](anh/O11.png) |
| Tài nguyên O11 | Backend **24.12MiB**, WebApi **40.18MiB**, giới hạn 5.645GiB | [shutdown](evidence/shutdown.log) |
| PT1–PT4 và BT4 | Đủ assertion/log/ảnh; cấu hình lỗi đã khôi phục | Mục 4, [B7](anh/B7.png) |

HTTP có **20 + 11 ca**, từng ca có mong đợi. Script gọi HTTP/client/Docker/RabbitMQ thật, kiểm tra status/body/số task/queue/state; không tạo dữ liệu kết quả giả. Timestamp, ID, elapsedMs thay đổi khi chạy lại. [final-audit.json](evidence/final-audit.json) là bảng kiểm cuối; [screenshot-manifest.json](evidence/screenshot-manifest.json) là danh sách ảnh, kích thước, checksum.

Để chạy lại từ thư mục Bai8 sau khi up hai hệ thống theo mục 2:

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
python final-audit.py
```

PT4 dùng finally trả cấu hình về rabbitmq. Nếu ngắt cưỡng bức cả script, kiểm tra cấu hình trước khi tiếp tục. `final-audit.py` đối chiếu ID thất bại 68207 của phiên đã ghi nhận; chạy trên phiên khác cần điều chỉnh ID đó. Các phase ghi đè log cùng tên khi chạy lại, nên giữ bản bằng chứng riêng nếu cần so sánh.

## 7. Ảnh từng bước

PNG là chụp màn hình thật, có thao tác/kết quả/MSSV/đồng hồ, không dựng ảnh hoặc lấy từ slide. B6 là VS Code REST Client. O4/O11/PT4 hiển thị lệnh đọc/lọc transcript thật, ghi rõ trên màn hình; log gốc vẫn được lưu.

| Ảnh | Nội dung |
|---|---|
| [B1](anh/B1.png) | Hai terminal dotnet run + GET status 200 |
| [B2](anh/B2.png) | Hai container healthy, cấu hình docker-compose |
| [B3](anh/B3.png) | elapsedMs >1000, log retry 1 và 2 |
| [B4](anh/B4.png) | Bốn container EduSubmit, health và cổng |
| [B5](anh/B5.png) | Client nhận điểm + Connections có MSSV/node |
| [B6](anh/B6.png) | requests.http + HTTP 200 Graded trong VS Code |
| [B7](anh/B7.png) | Analytics và binding exchange |
| [O1](anh/O1.png) | Build, solution, StudentInfo |
| [O4](anh/O4.png) | Ba phép đo cấu hình phân lớp |
| [O5](anh/O5.png) | Health khi Backend dừng/phục hồi |
| [O7](anh/O7.png) | Dockerfile nhiều giai đoạn và image |
| [O11](anh/O11.png) | SIGTERM/0, SIGKILL/137, RAM |
| [E3](anh/E3.png) | Dockerfile/image EduSubmit và .env |
| [PT1a](anh/PT1a.png), [PT1b](anh/PT1b.png) | Không key/có key |
| [PT2a](anh/PT2a.png), [PT2b](anh/PT2b.png) | Ready 3/Consumers 0 và chấm đủ ba bài |
| [PT3a](anh/PT3a.png), [PT3b](anh/PT3b.png) | Broker dừng và sau tự recovery |
| [PT4](anh/PT4.png) | Sai localhost, Exited, khôi phục cấu hình |

![B1](anh/B1.png)
![B2](anh/B2.png)
![B3](anh/B3.png)
![B4](anh/B4.png)
![B5](anh/B5.png)
![B6](anh/B6.png)

## 8. Nhật ký thực hành và đối chiếu chấm điểm

Ngày **30/12/2026**, giờ máy UTC+7:

| Giai đoạn | Việc thực hiện |
|---|---|
| Đọc đề | Đọc cả hai PDF; đối chiếu O1–O11, E1–E7, PT1–PT4, thang 4/2/2/1/1 |
| O1–O6 | Solution, MSSV, HTTP, cấu hình, health, fault switch và worker nền; build |
| O7–O10 | Dockerfile/Compose/retry/timeout/key; build và đo thực tế |
| E1–E4 | Chép Bài 7, health, Dockerfile/Compose, cổng riêng, volume broker |
| Trước PT | Commit 96b892b chứa dự đoán và bộ HTTP |
| E5–E7 | Bốn container, SignalR 68201, HTTP 68202, lỗi 400/404 |
| PT1–PT4 | Chạy/chụp/lưu số liệu; khôi phục broker và worker |
| BT4 | Analytics nhận event 68209, binding độc lập |
| Hoàn thiện | Native B1, ba phép đo ưu tiên, stop/kill, tài nguyên, ảnh bổ sung, README, audit |

| Tiêu chí Bài 8 | Điểm tối đa | Đối chiếu |
|---|---:|---|
| Chạy được | 4 | B1–B6, 2+4 Dockerfile, compose, health, MSSV khớp; build/chạy thật |
| Phá thử có ảnh | 2 | PT1–PT4 có dự đoán trước, kết quả/mã thật, giải thích và ảnh |
| Giải thích | 2 | Ba câu mục 5 có hostname/PID/task/job/log/image/container thật |
| requests.http | 1 | 20 ca Ops, 11 ca Edu, có mong đợi/thành công/lỗi |
| Git & PR | 1 | Hơn 8 commit cục bộ theo bước, không bin/obj; **chưa push/PR do yêu cầu chưa nộp** |
| Cộng BT4 | ≤0,5 | Dockerfile/service Analytics, kết quả thật B7; điểm do giảng viên quyết định |

Lịch sử: `git log --oneline` tại đây và [git-history.log](evidence/git-history.log). `b736d67` tạo solution, `96b892b` lưu dự đoán. Khi được phép nộp, đặt bài trong `Đàm Văn Việt - dtc245200682/Bai8/` trên fork `Viet0810/CNTTK23E`, giữ lịch sử bước, kiểm tra đúng tài khoản/email, rồi mới push và mở PR `Bai8 - dtc245200682 - Đàm Văn Việt`. Hiện chỉ hoàn thiện cục bộ, không có link PR/push được công bố.

Giới hạn: store/key/kết quả notification và bộ đếm còn trong RAM; broker là phụ thuộc chung; health EduSubmit là liveness nông; chưa làm BT3 đầy đủ hoặc exactly-once qua restart. Đây là giới hạn đã nhận diện và giải thích, không phải chức năng đã triển khai.

## 9. Output thực tế cho Câu 1

Output image/container nguyên văn được cập nhật sau lần audit cuối bên dưới; bản đầy đủ ở evidence.



<!-- ACTUAL-OUTPUT -->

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

Lần audit ban đầu có **54 mục kỹ thuật đạt**; mục ảnh khi đó chỉ kiểm tra tồn tại/kích thước nên đã bỏ lọt B3 chụp sai cửa sổ. B3 đã được chạy/chụp lại; cả 20 ảnh đã được mở kiểm tra nội dung riêng, ghi ở [image-review.json](evidence/image-review.json). Sau kiểm chứng đã tắt container riêng của bài; xem [cleanup.log](evidence/cleanup.log) và [cleanup-image-fix.log](evidence/cleanup-image-fix.log). Muốn chạy lại dùng lệnh mục 2.
