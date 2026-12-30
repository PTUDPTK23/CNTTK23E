# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi (PI 8.2 – 8.3)

## Thông tin sinh viên
- **Họ và tên:** Trần Thị Dung
- **MSSV:** `dtc245200209`
- **4 chữ số cuối MSSV:** `0209` (`IdBase = 20900` → mã job / mã bài nộp bắt đầu từ `20901`)
- **Tên project Docker Compose:** `opsdemo-dtc245200209` (Phần 2) và `edusubmit-dtc245200209` (Phần 3)
- **Node RabbitMQ:** `rabbit@rmq-dtc245200209`
- **Môi trường chạy thực tế:** .NET SDK `10.0.403`, Docker Desktop `4.96.0` (Engine `29.9.1`), RabbitMQ `3.13.7` (`rabbitmq:3-management`), máy `DUNG` (Windows).

---

## Cấu trúc thư mục

```text
Bai 8/
├── OpsDemo/                                     # Phần 2 – 8 kỹ thuật vận hành trên 2 dịch vụ nhỏ
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env                                     # MSSV=dtc245200209
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                            # 18 ca kiểm thử đầy đủ (có "Mong đợi")
│   └── src/
│       ├── Shared/StudentInfo.cs                # Mssv = "dtc245200209", dùng chung cho 2 project
│       ├── WebApi/                              # Program.cs, WebApi.csproj, appsettings.json, Dockerfile
│       └── BackendWorker/                       # Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile
├── EduSubmitCompose/                            # Phần 3 + Phần 5 (BT3, BT4) – EduSubmit trong Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml
│   ├── .env                                     # MSSV=dtc245200209
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                            # 9 ca kiểm thử đầy đủ (có "Mong đợi")
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Submission.RealtimeClient.Dockerfile
│   │   └── Analytics.Worker.Dockerfile          # BT4
│   └── src/
│       ├── EduSubmit.Contracts/                 # StudentInfo.cs (dtc245200209), Messages.cs
│       ├── Submission.Api/                      # + /health, --health, BT3 trả 503 + Failed
│       ├── Notification.Api/                    # + /health, --health, machine
│       ├── Grading.Worker/                      # + BT3 retry backoff + jitter khi kết nối RabbitMQ
│       ├── Analytics.Worker/                    # + BT4 chạy trong Docker Compose + retry kết nối
│       └── Submission.RealtimeClient/           # Chạy bằng docker compose run --rm realtime-client
├── anh/                                         # Đủ 14 ảnh: B1–B7, PT1a, PT1b, PT2a, PT2b, PT3a, PT3b, PT4
└── README.md
```

---

## Hướng dẫn khởi chạy nhanh

### 1. Phần 2 – `OpsDemo`
```powershell
cd "D:\Bai 8\OpsDemo"
docker compose up -d --build
docker compose ps
# Kiểm thử bằng OpsDemo/requests.http (18 ca)
# Dừng và dọn container:
docker compose down
```

### 2. Phần 3 + BT3 & BT4 – `EduSubmitCompose`
```powershell
cd "D:\Bai 8\EduSubmitCompose"
docker compose --profile client build
docker compose up -d
docker compose ps
# Chạy máy khách container:
docker compose run --rm realtime-client
# Kiểm thử bằng EduSubmitCompose/requests.http (9 ca)
# Dừng và dọn container:
docker compose down
```

---

## Danh sách ảnh minh chứng (B1–B7)

| Ảnh | Bước | Nội dung minh chứng (có dấu hiệu chính chủ `dtc245200209`) | Hình ảnh |
| :--- | :--- | :--- | :---: |
| **B1** | O3 | 2 terminal `dotnet run` (`BackendWorker` :5100, `WebApi` :5000) + Ca 4 `GET /api/status` trả `200`, `"student": "dtc245200209"`, `elapsedMs: 79`, `backend: "DUNG"`, `processId: 14696` | ![B1](anh/B1.png) |
| **B2** | O8 | `docker compose ps` đủ 2 container `opsdemo-dtc245200209-backendworker-1` và `opsdemo-dtc245200209-webapi-1` đều `(healthy)` + Ca 3 `"runMode": "docker-compose"`, `"backendUrl": "http://backendworker:8080"` | ![B2](anh/B2.png) |
| **B3** | O9 | Ca 6 `GET /api/status` vẫn `200 OK` với `elapsedMs: 2521` (sau khi bật `fail x 2`) + `docker compose logs -f webapi` hiện `[dtc245200209] Thu lai lan 1 sau 988 ms`, `Thu lai lan 2 sau 1443 ms` | ![B3](anh/B3.png) |
| **B4** | E5 | `docker compose ps` đủ 4 container `edusubmit-dtc245200209-*` (3 container `(healthy)`, `grading-worker` `Up`, cột PORTS `5200`, `5300`, `5672`, `15672`) + `docker images edusubmit/*` | ![B4](anh/B4.png) |
| **B5** | E6 | `docker compose run --rm realtime-client` nộp `20913` và nhận SignalR `score=8` + RabbitMQ UI tab Connections hiện `Notification.Api-dtc245200209`, `Grading.Worker-dtc245200209` và node `rabbit@rmq-dtc245200209` | ![B5](anh/B5.png) |
| **B6** | E7 | Tệp `EduSubmitCompose/requests.http` bên trái + phản hồi Ca 3 (`machine: "16694380283d"`), Ca 4 (`202`, `20902`), Ca 5 (`200`, `"status": "Graded"`, `"score": 8`, `"studentId": "dtc245200209"`), Ca 6 (`Processing`) bên phải | ![B6](anh/B6.png) |
| **B7** | BT3 & BT4 | Log retry kết nối RabbitMQ của `grading-worker` (`1.2s -> 2.3s -> 4.3s -> thành công lần 4`), API trả `503` + `Failed` cho `20902` khi RabbitMQ tắt, log `analytics-worker` và exchange `edusubmit.submission.events` trên RabbitMQ UI | ![B7](anh/B7.png) |

---

## Tổng hợp kết quả kiểm thử thực tế

### Phần 2 – `OpsDemo` (O1–O11)

| Mã ca | Kiểm tra | Mong đợi | Kết quả thực tế trên máy `DUNG` | Trạng thái |
| :--- | :--- | :--- | :--- | :---: |
| **O1-1..2** | `dotnet build`, mở `OpsDemo.slnx` | 0 lỗi, 2 project | `0 Warning(s), 0 Error(s)`, đủ `WebApi` và `BackendWorker` | **ĐẠT** |
| **O2-1..3** | `GET :5100/`, `GET :5100/api/work` | Có `[dtc245200209]`, `calls` tăng | `BackendWorker (Bai 8) [dtc245200209] dang chay tren may DUNG.`, `calls` tăng từng lần gọi | **ĐẠT** |
| **O3-1..3** | Ca 4 bình thường & khi tắt Backend | `200` (cùng máy `DUNG`); tắt Backend → `503` | `200`, `elapsedMs: 79`, `processId: 14696`; tắt Backend → `503`, `"detail": "Sau 4157 ms. Loi: HttpRequestException"` | **ĐẠT** |
| **O4-1..4** | Cấu hình phân lớp 3 lần chạy | `appsettings.json` < `bien-moi-truong` < `dong-lenh` | Lần 1: `appsettings.json`; Lần 2 (`DEMO_RunMode`): `bien-moi-truong`; Lần 3 (`--RunMode=dong-lenh`): `dong-lenh` | **ĐẠT** |
| **O5-1..3** | `/health` & `/health/ready` khi Backend bật/tắt | Bật: cả 2 `200 Healthy`; Tắt: `/health` `200`, `/health/ready` `503 Unhealthy` | Bật: `Healthy [200]`, `Healthy [200]`; Tắt: `Healthy [200]`, `Unhealthy [503]` | **ĐẠT** |
| **O6-1..3** | `DemoWorkerService` & công tắc lỗi | Log `Worker bat dau`, `fail` trả `503` | `[dtc245200209] Worker bat dau. PID=10560, May=DUNG` | **ĐẠT** |
| **O8-1..6** | `docker compose up -d --build`, `ps`, Ca 3, Ca 4, stop Backend | 2 container `(healthy)`, 2 mã container khác nhau | `webapi: dcce60fa67a7`, `backend: 2ed17797125d`, `processId: 1`, `runMode: "docker-compose"`, `backendUrl: "http://backendworker:8080"` | **ĐẠT** |
| **O9-1..2** | Ca 5 (`fail x 2`) → Ca 6 | `200`, `elapsedMs > 1000`, log 2 lần retry | `200 OK` sau `2521 ms`; log: `Thu lai lan 1 sau 988 ms (HTTP 503)`, `Thu lai lan 2 sau 1443 ms (HTTP 503)` | **ĐẠT** |
| **O9-3** | Ca 7 (`slow 3000ms`) → Ca 8 | `200`, log `TimeoutRejectedException` | `200 OK` sau `2492 ms`; log: `Thu lai lan 1 sau 459 ms. Ly do: TimeoutRejectedException` | **ĐẠT** |
| **O9-4..5** | Ca 9 (`fail x 10`) → Ca 10, Ca 11 | `503` sau 4 lần thử; Ca 11 `204` | `503`, `"detail": "Da thu toi da 4 lan trong 3226 ms. Loi cuoi: HttpRequestException"` (`1316ms`, `797ms`, `1099ms`); Ca 11: `204` | **ĐẠT** |
| **O10-1..3** | Ca 18 (`POST /api/jobs`), Ca 16, Ca 17 | `201` (`jobId: 20901`), sau 5s `done: true`, JSON hỏng `400` | Ca 18: `201`, `jobId: 20901`, `taskNo: 1`; Ca 16: `done: false` → sau 6s `done: true`; Ca 17: `400` | **ĐẠT** |
| **O11-1..4** | `stop` vs `kill`, `stats`, `images` | `stop` in `Tam biet!`; `kill` → `Exited (137)`; image ~342MB | `stop`: `[dtc245200209] Worker dang dung (SIGTERM)... da xu ly 1 task. Tam biet!`; `kill`: `Exited (137)`; RAM: `webapi` 29.05 MiB, `backendworker` 16.71 MiB; image: 343 MB / 342 MB | **ĐẠT** |

### Phần 3 – `EduSubmitCompose` (E1–E7)

| Mã ca | Kiểm tra | Mong đợi | Kết quả thực tế | Trạng thái |
| :--- | :--- | :--- | :--- | :---: |
| **E1–E2** | Chép code Bài 7, thêm `/health`, `--health` | `dotnet build` 0 lỗi | `0 Warning(s), 0 Error(s)` cho cả 6 project | **ĐẠT** |
| **E5-1..2** | `docker compose --profile client build`, `up -d`, `ps` | 4 image Built; 4 container `Up`, 3 `(healthy)` | Đủ 4 container `edusubmit-dtc245200209-*`, 3 `(healthy)`, worker `Up` | **ĐẠT** |
| **E6-1..3** | `docker compose run --rm realtime-client` + RabbitMQ UI | Nhận điểm qua SignalR sau ~2s, `rabbit@rmq-dtc245200209` | Nộp `20901` (và `20913` lúc chụp B5) → nhận `SignalR: da cham xong, score=8`; tab Connections có `Grading.Worker-dtc245200209`, `Notification.Api-dtc245200209` | **ĐẠT** |
| **E7-1 (Ca 1, 2)** | `GET :5200/health`, `GET :5300/health` | `200 Healthy` | Cả hai trả `200 Healthy` | **ĐẠT** |
| **E7-2 (Ca 3)** | `GET :5300/` | Có MSSV và `machine` là mã container | `{"service":"Notification.Api","student":"dtc245200209","machine":"16694380283d","status":"running"}` | **ĐẠT** |
| **E7-3..5 (Ca 4–6)** | Nộp bài → đọc thông báo → hỏi lại API | `202 Processing` → `200 Graded` (`score=8`) → API vẫn `Processing` | Ca 4: `202`, `submissionId: 20902`; Ca 5: `200`, `score: 8`, `status: "Graded"`; Ca 6: `200`, `status: "Processing"` | **ĐẠT** |
| **E7-6..7 (Ca 7, 8)** | Bài không tồn tại (`99999`), JSON hỏng | `404`, `400` | Ca 7: `404 Not Found`; Ca 8: `400 Bad Request` | **ĐẠT** |

---

## Phần 4 – Phá thử PT1–PT4

### Bảng tổng hợp 4 ca phá thử

| Ca | Thao tác | Dự đoán (ghi trước khi chạy) | Kết quả thực tế quan sát được | Ảnh | Giải thích (vì sao) |
| :--- | :--- | :--- | :--- | :---: | :--- |
| **PT1** | OpsDemo bật `lose-reply` × 1 (Ca 12), gửi `POST /api/jobs` không có khóa (Ca 13) rồi xem Ca 16; bật lại `lose-reply` × 1 (Ca 14), gửi `POST /api/jobs` có `Idempotency-Key: dtc245200209-bai-01` (Ca 15) rồi xem Ca 16 | Không có `Idempotency-Key`, WebApi sẽ tưởng yêu cầu lỗi và gửi lại `POST`, khiến Backend tạo thành 2 task trùng cho cùng 1 job. Khi có `Idempotency-Key`, Backend sẽ nhận ra khóa trùng và chỉ giữ đúng 1 task | **PT1a (không khóa):** Backend tạo `task #1` (`job=20901`) rồi trả 500; WebApi thử lại lần 1 sau `906 ms` (`HTTP 500`) → Backend tạo trùng `task #2` (`job=20901`); Ca 13 trả `201` (`elapsedMs: 1012`), Ca 16 có `count: 2` (cả `#1`, `#2` đều `jobId: 20901`). **PT1b (có khóa):** Backend tạo `task #3` (`job=20902`, key `dtc245200209-bai-01`) rồi trả 500; WebApi thử lại sau `1285 ms` → Backend ghi `TRUNG KHOA - tra lai ket qua cu`; Ca 15 trả `200` (`replay: true`, `taskNo: 3`), Ca 16 có `count: 3` (`jobId: 20902` chỉ có đúng 1 task `#3`) | ![PT1a](anh/PT1a.png)<br>![PT1b](anh/PT1b.png) | Đúng dự đoán. Đây là lỗi **bỏ sót khi gửi (send-omission)** thuộc nhóm **Omission** trong 5 dạng lỗi Tanenbaum: Backend đã xử lý xong nhưng phản hồi bị mất (giả lập bằng HTTP 500). Vì `StandardResilienceHandler` thử lại cả phương thức `POST` (mà `POST` vốn **không lũy đẳng**), gửi lại khi thiếu khóa sẽ làm việc 2 lần. Header `Idempotency-Key` giúp biến thao tác tạo task trở nên **lũy đẳng**: Backend lưu bảng ánh xạ `key -> kết quả`, gặp khóa cũ sẽ trả lại kết quả cũ (`replay: true`) thay vì tạo task mới |
| **PT2** | Dừng `grading-worker`, chạy `docker compose run --rm --no-deps realtime-client`, gửi thêm 2 bài bằng Ca 4, xem tab Queues trên RabbitMQ UI, rồi `docker compose start grading-worker` và xem log | `Submission.Api` vẫn nhận bài trả `202`, nhưng máy khách chờ quá 15 giây không có điểm; 3 bài sẽ nằm chờ trong hàng đợi `edusubmit.grading.jobs` (`Ready: 3`, `Consumers: 0`). Khi bật lại worker, cả 3 bài sẽ được chấm đủ mà không bị mất | `realtime-client` nộp `20914` (`202 Processing`) và báo `Qua thoi gian cho thong bao SubmissionGraded` sau 15 giây; 2 lần Ca 4 tạo `20915` và `20916` (`202 Accepted`). Trên RabbitMQ UI (`rabbit@rmq-dtc245200209`), hàng đợi `edusubmit.grading.jobs` có `Ready = 3`, `Consumers = 0`. Sau khi `start grading-worker`, worker lần lượt chấm đủ cả 3 bài đúng thứ tự FIFO: `20914` (`03:24:18`, `score=8`), `20915` (`03:24:20`, `score=6`), `20916` (`03:24:22`, `score=6`); `Ready` về `0`, `Consumers` lên `1` | ![PT2a](anh/PT2a.png)<br>![PT2b](anh/PT2b.png) | Đúng dự đoán. Đây là minh họa điển hình cho **lỗi một phần (partial failure)**: `grading-worker` dừng nhưng `submission-api`, `notification-api` và `rabbitmq` vẫn hoạt động bình thường. Nhờ giao tiếp bất đồng bộ qua **hàng đợi bền (`durable: true`)** và thông điệp `Persistent = true`, bài nộp không hề bị mất mà chỉ đến muộn, rồi được chấm đúng thứ tự khi worker sống lại. Phải truyền `--no-deps` khi chạy `realtime-client` vì trong `compose.yaml` nó khai báo `depends_on: grading-worker`; thiếu `--no-deps` thì Compose sẽ tự bật lại worker làm hỏng thí nghiệm |
| **PT3** | Dừng `rabbitmq`, gửi Ca 9 (`POST /api/submissions`) và Ca 1 (`GET /health`), chạy `docker compose ps`, rồi `docker compose start rabbitmq`, chờ ~28s, chạy `realtime-client` nộp bài mới và kiểm tra lại Ca 6 của bài nộp lúc tắt | `POST /api/submissions` sẽ lỗi `500` vì không kết nối được RabbitMQ, nhưng `/health` vẫn trả `200 Healthy` vì không kiểm tra RabbitMQ; bài nộp lúc tắt sẽ kẹt `Processing`. Khi bật lại RabbitMQ, các dịch vụ sẽ tự kết nối lại và bài mới chấm được | Khi dừng `rabbitmq`: Ca 9 trả `HTTP 500` sau `4081 ms`, nhưng Ca 1 `GET :5200/health` vẫn trả `200 Healthy`, `docker compose ps` vẫn ghi `submission-api` và `notification-api` là `Up (healthy)`, `grading-worker` là `Up`; kiểm tra Ca 6 với bài `20903` tạo lúc Ca 9 trả `{"submissionId":20903,"status":"Processing"}` mãi mãi. Sau khi `start rabbitmq` và chờ ~28 giây, `grading-worker` và `notification-api` tự khôi phục kết nối; nộp bài mới `20904` qua `realtime-client` nhận điểm `score=8` qua SignalR sau 2 giây | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) | Đúng dự đoán. RabbitMQ là **phụ thuộc chung (shared dependency)**: nó dừng thì toàn bộ luồng nộp–chấm–báo điểm tê liệt dù 3 container .NET vẫn `Up`. Endpoint `/health` chỉ là kiểm tra nông ("tiến trình còn sống không?"), **không** kiểm tra kết nối tới RabbitMQ nên vẫn báo `200 Healthy`. Do `Submission.Api` tăng bộ đếm và lưu `Processing` trước khi `PublishAsync`, lỗi khi publish khiến bài `20903` bị kẹt `Processing` mãi (lỗi im lặng — đã khắc phục ở BT3). Nhờ `AutorecoveringConnection` của RabbitMQ.Client, worker và `Notification.Api` tự kết nối lại khi RabbitMQ bật lại |
| **PT4** | Sửa tạm `RabbitMq__HostName: localhost` trong khối `grading-worker` của `compose.yaml`, chạy `docker compose up -d`, chờ 5s, chạy `docker compose ps -a` và `docker compose logs grading-worker`, sau đó khôi phục lại `rabbitmq` | `grading-worker` sẽ không kết nối được tới RabbitMQ và thoát ngay với trạng thái `Exited` vì trong container `localhost` trỏ vào chính container đó chứ không phải RabbitMQ | `docker compose up -d` chỉ tạo lại container `edusubmit-dtc245200209-grading-worker-1`. Sau 5 giây, `docker compose ps -a` báo `edusubmit-dtc245200209-grading-worker-1 ... Exited (139)`. Log ghi rõ: `BrokerUnreachableException ... Connection failed, host 127.0.0.1:5672 ---> SocketException (111): Connection refused`. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, worker chạy lại `Up` bình thường | ![PT4](anh/PT4.png) | Đúng dự đoán. Trong Docker, mỗi container có không gian mạng riêng nên `localhost` (`127.0.0.1`) là **chính container `grading-worker`**, nơi không có RabbitMQ nào nghe cổng 5672 → `Connection refused` → ngoại lệ không được bắt ở lần kết nối đầu làm tiến trình sập (`Exited (139)`). Ở Bài 7 dùng `localhost` vẫn chạy được vì tất cả tiến trình .NET chạy trực tiếp trên máy thật Windows và container RabbitMQ đã ánh xạ cổng `5672:5672` ra máy thật. Trong Compose phải dùng **tên service (`rabbitmq`)** để DNS mạng nội bộ `edusubmit-dtc245200209_default` phân giải sang IP của container RabbitMQ |

---

## Trả lời 3 câu hỏi giải thích (bằng số liệu thực tế trên máy)

### Câu 1: Image và container khác nhau thế nào? Minh họa bằng `docker images` và `docker compose ps` trên máy em

- **Image** là gói tĩnh, chỉ đọc (tương tự **class** trong C#), chứa mã đã biên dịch (`.dll`), .NET runtime và cấu hình khởi chạy (`ENTRYPOINT`, `HEALTHCHECK`). Image được tạo ra khi chạy `docker build` / `docker compose build`. Sửa code xong bắt buộc phải build lại image (`docker compose up -d --build`).
- **Container** là một thực thể đang chạy (hoặc đã dừng) được tạo ra từ image (tương tự đối tượng tạo bằng `new` trong C#), có tiến trình riêng (`PID=1`), tên máy (hostname 12 ký tự riêng như `dcce60fa67a7`, `2ed17797125d`, `16694380283d`), địa chỉ IP và hệ thống tệp riêng. Từ 1 image có thể tạo nhiều container độc lập.

**Kết quả thực tế lệnh `docker images` trên máy em** (cho thấy image chạy 2 giai đoạn chỉ ~302–343 MB, nhỏ hơn ~4 lần so với `sdk:10.0` 1,3 GB):
```text
IMAGE                                       ID             DISK USAGE   CONTENT SIZE   EXTRA
opsdemo-dtc245200209-backendworker:latest   58bfaf0b55f0        342MB         97.7MB   U
opsdemo-dtc245200209-webapi:latest          b6249f5592e2        343MB         98.1MB   U
edusubmit/grading-worker:bai8               cb68531a9b7b        302MB         84.7MB   U
edusubmit/notification-api:bai8             e59d7b92a847        342MB         97.8MB   U
edusubmit/realtime-client:bai8              d3de3dd3a0e6        303MB           85MB
edusubmit/submission-api:bai8               0a86b44f460d        342MB         97.8MB   U
mcr.microsoft.com/dotnet/aspnet:10.0        482bca7e7729        342MB         97.7MB
mcr.microsoft.com/dotnet/runtime:10.0       5248d1fe87c7        301MB         84.5MB
mcr.microsoft.com/dotnet/sdk:10.0           20ea3ff66cb4        1.3GB          357MB
```

**Kết quả thực tế lệnh `docker compose ps` trên máy em (EduSubmitCompose):**
```text
NAME                                        IMAGE                             COMMAND                  SERVICE            CREATED          STATUS                    PORTS
edusubmit-dtc245200209-grading-worker-1     edusubmit/grading-worker:bai8     "dotnet Grading.Work…"   grading-worker     19 seconds ago   Up 7 seconds
edusubmit-dtc245200209-notification-api-1   edusubmit/notification-api:bai8   "dotnet Notification…"   notification-api   19 seconds ago   Up 7 seconds (healthy)    0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200209-rabbitmq-1           rabbitmq:3-management             "docker-entrypoint.s…"   rabbitmq           19 seconds ago   Up 18 seconds (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc245200209-submission-api-1     edusubmit/submission-api:bai8     "dotnet Submission.A…"   submission-api     19 seconds ago   Up 7 seconds (healthy)    0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```
Ở trên, cột `IMAGE` (ví dụ `edusubmit/submission-api:bai8`) là **image** tĩnh, còn cột `NAME` (ví dụ `edusubmit-dtc245200209-submission-api-1`) là **container** đang chạy (`Up 7 seconds (healthy)`) được sinh ra từ image đó.

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`? (Dẫn ảnh PT4)

- Mỗi container trong Docker Compose có network namespace riêng (giống một máy riêng biệt). Vì vậy bên trong container `edusubmit-dtc245200209-grading-worker-1`, địa chỉ `localhost` (`127.0.0.1`) trỏ vào **chính container `grading-worker`**, không phải máy thật Windows và cũng không phải container RabbitMQ.
- Docker Compose tự tạo mạng nội bộ `edusubmit-dtc245200209_default` kèm máy chủ DNS nội bộ: tên service `rabbitmq` trong `compose.yaml` được phân giải thành địa chỉ IP nội bộ của container `edusubmit-dtc245200209-rabbitmq-1` (ví dụ `172.25.0.2`). Đồng thời hai dấu gạch dưới `__` trong biến môi trường `RabbitMq__HostName` ánh xạ trực tiếp sang khóa cấu hình .NET `RabbitMq:HostName` mà không cần sửa code.
- **Minh chứng từ ảnh [PT4.png](anh/PT4.png):** Khi sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker`, container lập tức bị sập với trạng thái `edusubmit-dtc245200209-grading-worker-1 Exited (139)` và log ghi rõ:
  ```text
  RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable
   ---> RabbitMQ.Client.Exceptions.ConnectFailureException: Connection failed, host 127.0.0.1:5672
   ---> System.Net.Sockets.SocketException (111): Connection refused
  ```
  Khi khôi phục lại `RabbitMq__HostName: rabbitmq`, container kết nối thành công qua mạng nội bộ và chạy ổn định ở trạng thái `Up`.

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào? (Số liệu thật trên máy em)

- **Dạng lỗi:** Đây là lỗi **bỏ sót khi gửi (send-omission)**, thuộc dạng lỗi **Omission** (bỏ sót) trong 5 dạng lỗi của Tanenbaum. Backend đã nhận và xử lý xong yêu cầu (đã ghi task vào `TaskStore`), nhưng phản hồi bị mất trên đường về (được giả lập bằng chế độ `lose-reply` trả HTTP `500`).
- **Vì sao sinh ra 2 task (PT1a – không có `Idempotency-Key`):** `WebApi` dùng `AddStandardResilienceHandler`, mặc định tự thử lại khi gặp HTTP `500` kể cả với `POST` (vốn **không lũy đẳng**). Trên máy em với `jobId = 20901`:
  1. Lần gọi đầu: Backend tạo `task #1` cho `job=20901` rồi giả lập mất phản hồi (trả `500`).
  2. `WebApi` log `[dtc245200209] Thu lai lan 1 sau 906 ms. Ly do: HTTP 500` và gửi lại đúng `POST /api/tasks` với `job=20901`.
  3. Backend không biết đây là yêu cầu gửi lại nên tạo thêm `task #2` cho cùng `job=20901`. Kết quả Ca 16 có `count: 2`, gồm cả `taskNo: 1` và `taskNo: 2` đều mang `jobId: 20901` (trùng dữ liệu).
- **Cách `Idempotency-Key` sửa lỗi (PT1b – có khóa `dtc245200209-bai-01`):** Client gửi kèm header duy nhất `Idempotency-Key: dtc245200209-bai-01`, `WebApi` chuyển tiếp header này sang Backend, và Backend lưu cặp `key -> BackendTaskResult` trong `ConcurrentDictionary`. Trên máy em với `jobId = 20902`:
  1. Lần gọi đầu: Backend tạo `task #3` cho `job=20902`, lưu khóa `dtc245200209-bai-01 -> task #3`, rồi giả lập mất phản hồi (trả `500`).
  2. `WebApi` thử lại sau `1285 ms` kèm đúng header `Idempotency-Key: dtc245200209-bai-01`.
  3. Backend tra thấy khóa đã tồn tại, ghi log `-> task #3 (TRUNG KHOA - tra lai ket qua cu)` và trả `200 OK` với `"replay": true`, **không** tạo task #4. Kết quả Ca 16 có `count: 3`, trong đó `jobId: 20902` chỉ có đúng **1 task duy nhất (`taskNo: 3`)**. Đây chính là công thức thực tế: *chính xác một lần (exactly-once) ≈ gửi lại (at-least-once) + máy chủ lũy đẳng*.

---

## Phần 5 – Bài tập cộng điểm (BT3 & BT4)

**Ảnh minh chứng tổng hợp:** ![B7](anh/B7.png)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
1. **Retry kết nối ban đầu có backoff + jitter trong `Grading.Worker` (và `Analytics.Worker`):** Thử kết nối tối đa 6 lần với độ trễ tăng theo cấp số nhân `1, 2, 4, 8 s` cộng nhiễu ngẫu nhiên (`Random.Shared.NextDouble() * 0.6`). Khi khởi động `grading-worker` trước khi `rabbitmq` sẵn sàng, log thực tế trên máy:
   ```text
   [dtc245200209] Chua ket noi duoc RabbitMQ 'rabbitmq' (lan 1/6). Thu lai sau 1.2 s...
   [dtc245200209] Chua ket noi duoc RabbitMQ 'rabbitmq' (lan 2/6). Thu lai sau 2.3 s...
   [dtc245200209] Chua ket noi duoc RabbitMQ 'rabbitmq' (lan 3/6). Thu lai sau 4.3 s...
   [dtc245200209] Ket noi RabbitMQ 'rabbitmq' thanh cong o lan thu 4.
   ```
2. **Tự khởi động lại khi thoát do lỗi:** Đã thêm `restart: on-failure` cho tất cả các dịch vụ .NET (`submission-api`, `notification-api`, `grading-worker`, `analytics-worker`) trong `EduSubmitCompose/compose.yaml`.
3. **Bắt lỗi publish trong `Submission.Api` – đánh dấu `Failed` và trả `503`:** Khi dừng RabbitMQ và gửi `POST /api/submissions`, API không còn trả `500` và để bài kẹt `Processing` mãi mà đánh dấu bài `20902` sang `"Failed"` và trả `HTTP 503 Service Unavailable`:
   ```json
   {
     "title": "Hang doi tam thoi khong san sang",
     "detail": "Bai 20902 chua duoc nhan cham do khong ket noi duoc RabbitMQ (BrokerUnreachableException). Vui long thu lai sau.",
     "submissionId": 20902,
     "status": "Failed",
     "retryAfterSeconds": 5
   }
   ```
   Kiểm tra lại `GET :5200/api/submissions/20902` trả về `{"submissionId":20902,"status":"Failed"}`.
4. **Vì sao `503` tốt hơn `500` cho máy khách có retry?**
   - Mã `503 Service Unavailable` mang ngữ nghĩa rõ ràng là **lỗi tạm thời của hạ tầng/phụ thuộc** ("dịch vụ tạm thời chưa sẵn sàng, hãy thử lại sau" — kèm `retryAfterSeconds: 5`), giúp bộ chịu lỗi (như `StandardResilienceHandler` / Polly) và cân bằng tải biết rằng **nên chờ rồi thử lại (retry có backoff)**.
   - Ngược lại, mã `500 Internal Server Error` thường biểu thị **lỗi logic/ngoại lệ không kiểm soát trong chương trình**, dễ gây nhầm lẫn là bug code và không cung cấp thông tin hướng dẫn thử lại rõ ràng.
   - Ngoài ra, việc chuyển trạng thái bài sang `Failed` thay vì bỏ mặc ở `Processing` loại bỏ **lỗi im lặng**, giúp cả người dùng lẫn hệ thống giám sát biết chắc bài chưa được đưa vào hàng đợi để nộp lại an toàn.

### BT4 – Đưa `Analytics.Worker` vào Docker Compose
- Đã tạo `EduSubmitCompose/docker/Analytics.Worker.Dockerfile` (dùng khuôn 2 giai đoạn `sdk:10.0` → `runtime:10.0`) và thêm khối service `analytics-worker` vào `EduSubmitCompose/compose.yaml` mà **không sửa `Notification.Api`**.
- Kiểm tra chạy thực tế khi nộp bài `20901`:
  ```text
  analytics-worker-1 | [dtc245200209] [03:28:41] submission.received ... Thong ke: da nhan 1 bai, da cham 0 bai
  analytics-worker-1 | [dtc245200209] [03:28:43] submission.graded   ... Thong ke: da nhan 1 bai, da cham 1 bai
  ```
- Kiểm tra bindings trên exchange `edusubmit.submission.events` (RabbitMQ `rabbit@rmq-dtc245200209`) có đủ cả 2 hàng đợi độc lập:
  - `edusubmit.notifications.submission-graded` ← `submission.graded`
  - `edusubmit.analytics.submission-events` ← `submission.received`, `submission.graded`
