# Bài 8: Vận hành hệ thống phân tán – Đa tiến trình, Container, Quan sát và Xử lý lỗi

- **Họ và tên:** Nguyễn Mạnh Cường
- **MSSV:** `dtc245200124`
- **Học phần:** Phát triển ứng dụng phân tán (Giảng viên: TS. Dương Thu Mây – ICTU)
- **Mã job / mã bài nộp bắt đầu từ:** `12401` (`int.Parse("0124") * 100 + 1`)

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                       # StudentInfo.Mssv = "dtc245200124", .env: MSSV=dtc245200124
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env
│   ├── .dockerignore
│   ├── requests.http              # 16 ca kiểm thử (có "Mong đợi")
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── BackendWorker/         # Dockerfile 2 giai đoạn, cổng 5100 -> 8080
│       └── WebApi/                # Dockerfile 2 giai đoạn, cổng 5000 -> 8080
├── EduSubmitCompose/              # StudentInfo.Mssv = "dtc245200124", .env: MSSV=dtc245200124
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml               # rabbitmq + 3 dịch vụ + profile client
│   ├── .env
│   ├── .dockerignore
│   ├── requests.http              # 9 ca kiểm thử (có "Mong đợi")
│   ├── docker/                    # 4 Dockerfile (Submission.Api, Notification.Api, Grading.Worker, RealtimeClient)
│   └── src/                       # Mã nguồn Bài 7.3 + /health & --health ở 2 API
├── anh/
│   ├── B1.png … B6.png
│   ├── PT1a.png  PT1b.png
│   ├── PT2a.png  PT2b.png
│   ├── PT3a.png  PT3b.png
│   └── PT4.png
└── README.md
```

## 2. Dấu hiệu chính chủ (MSSV `dtc245200124`)

- **Tên container:** `opsdemo-dtc245200124-webapi-1`, `opsdemo-dtc245200124-backendworker-1`, `edusubmit-dtc245200124-rabbitmq-1`, `edusubmit-dtc245200124-submission-api-1`, `edusubmit-dtc245200124-notification-api-1`, `edusubmit-dtc245200124-grading-worker-1`.
- **Node RabbitMQ:** `rabbit@rmq-dtc245200124`.
- **Kết nối RabbitMQ:** `Grading.Worker-dtc245200124`, `Notification.Api-dtc245200124`.
- **Log & JSON:** tiền tố `[dtc245200124]`, trường `"student": "dtc245200124"`, `"studentId": "dtc245200124"`.
- **Mã job / mã bài nộp:** `12401`, `12402`, `12403`, ...

## 3. Ảnh minh chứng các bước (B1–B6)

| Ảnh | Bước | Kết quả thực tế |
|---|---|---|
| B1 | OpsDemo 2 tiến trình (`dotnet run`) | BackendWorker `:5100` (`PID=28204`), WebApi `:5000`; ca 4 `GET /api/status` trả `200`, `elapsedMs: 89`, `"student": "dtc245200124"`. ![](anh/B1.png) |
| B2 | OpsDemo trong Docker Compose | `opsdemo-dtc245200124-backendworker-1` và `opsdemo-dtc245200124-webapi-1` đều `healthy`; ca 3 `GET /api/config` trả `"runMode": "docker-compose"`, `"backendUrl": "http://backendworker:8080"`. ![](anh/B2.png) |
| B3 | Retry + backoff + jitter (ca 5–6) | Bật `fail × 2`; log WebApi hiện `[dtc245200124] Thu lai lan 1 sau 578 ms. Ly do: HTTP 503` và `Thu lai lan 2 sau 1117 ms. Ly do: HTTP 503`; ca 6 trả `200` sau `1804 ms`. ![](anh/B3.png) |
| B4 | EduSubmitCompose `up` | 4 container `edusubmit-dtc245200124-...` đều `Up`, 3 container `healthy` (`rabbitmq`, `submission-api`, `notification-api`), `grading-worker` không mở cổng và không có `HEALTHCHECK`. ![](anh/B4.png) |
| B5 | Máy khách container + RabbitMQ | `docker compose run --rm realtime-client` nộp `12401`, nhận SignalR `score=8` sau ~2 s; RabbitMQ node `rabbit@rmq-dtc245200124` có 2 kết nối `Notification.Api-dtc245200124` và `Grading.Worker-dtc245200124`. ![](anh/B5.png) |
| B6 | `EduSubmitCompose/requests.http` | Ca 1–8 đạt đúng mong đợi; ca 5 trả `200 Graded`, `submissionId: 12401`, `studentId: "dtc245200124"`, `score: 8`. ![](anh/B6.png) |

## 4. Bảng 4 ca phá thử (PT1–PT4)

| Ca | Thao tác | Dự đoán (viết TRƯỚC) | Kết quả thấy (số liệu thật) | Ảnh | Giải thích (vì sao) |
|---|---|---|---|---|---|
| **PT1** | OpsDemo bật `lose-reply × 1`: (a) `POST /api/jobs` **không** khóa; (b) `POST /api/jobs` **có** `Idempotency-Key: dtc245200124-bai-01` | (a) Không khóa thì retry có thể tạo 2 task trùng cho 1 job. (b) Có khóa thì Backend nhận ra trùng và không tạo thêm task mới. | (a) `job=12401`: Backend tạo `task #1`, trả giả lập 500; WebApi thử lại sau `810 ms` -> tạo thêm `task #2` (**TRÙNG**), trả `201` sau `840 ms`. (b) `job=12402`: Backend tạo `task #3`, trả giả lập 500; thử lại với cùng khóa -> log `TRUNG KHOA - tra lai ket qua cu`, trả `200`, `replay: true`. `GET /api/tasks` trả `count: 3`. | ![](anh/PT1a.png)<br>![](anh/PT1b.png) | Đây là lỗi **bỏ sót khi gửi (send-omission)**: máy chủ đã xử lý xong nhưng phản hồi bị mất (trả 500). Client không phân biệt được mất yêu cầu hay mất phản hồi nên **thử lại POST**. Vì POST không **lũy đẳng** nên lần gọi lại tạo thêm bản ghi trùng. Khi gửi kèm `Idempotency-Key`, máy chủ tra kho khóa và áp dụng quy tắc **khóa cũ → kết quả cũ** (`replay: true`) nên chỉ tạo đúng 1 task. |
| **PT2** | Dừng `grading-worker`, nộp 3 bài (`--no-deps`), xem tab Queues, rồi `start` lại worker | Nếu không có hàng đợi thì sẽ mất bài hoặc API lỗi. Với RabbitMQ durable, API vẫn nhận 202 và bài nằm chờ đến khi bật worker. | `realtime-client --no-deps` nộp `12403` -> báo `Qua thoi gian cho thong bao SubmissionGraded.`. Ba bài `12408`, `12409`, `12410` gửi khi worker tắt đều nhận `202 Accepted`; hàng đợi `edusubmit.grading.jobs` có **`Ready = 3, Consumers = 0`**. Sau khi `start grading-worker`, worker chấm đủ theo đúng thứ tự: `12408 (03:12:27) → 12409 (03:12:29) → 12410 (03:12:31)`, `score=8`. | ![](anh/PT2a.png)<br>![](anh/PT2b.png) | Đây là minh chứng rõ cho **lỗi một phần** trong hệ bất đồng bộ: `grading-worker` chết nhưng `Submission.Api` và `RabbitMQ` vẫn chạy nên sinh viên vẫn nộp được bài. Nhờ **hàng đợi durable** (`edusubmit.grading.jobs`) lưu bền trên RabbitMQ, job không bị mất mà nằm chờ cho tới khi worker sống lại và tiêu thụ theo **thứ tự** FIFO. |
| **PT3** | Dừng `rabbitmq`: gọi ca 9 (`POST /api/submissions`) và ca 1 (`GET /health`); sau đó `start` lại `rabbitmq` và nộp bài mới | RabbitMQ tắt thì API không thể đẩy job (có thể trả 500), nhưng `/health` vẫn có thể trả 200 nếu chỉ kiểm tra tiến trình. Bật lại RabbitMQ thì dịch vụ có thể tự kết nối lại. | Khi dừng `rabbitmq`: ca 9 trả **`HTTP 500`** sau `4.037 s` (log `BrokerUnreachableException: Name or service not known`), ca 1 `GET :5200/health` vẫn trả **`200 Healthy`**, 3 container .NET vẫn `Up`. Sau khi `start rabbitmq` và chờ ~15 s: `/api/connections` hiện lại `Notification.Api-dtc245200124` và `Grading.Worker-dtc245200124` (`running`); chạy `realtime-client` nộp `12407` nhận SignalR `score=8` sau ~2 s. | ![](anh/PT3a.png)<br>![](anh/PT3b.png) | RabbitMQ là **phụ thuộc chung** của toàn bộ luồng nộp–chấm–báo điểm: khi nó dừng, mọi chức năng nghiệp vụ ngừng hoạt động dù 3 tiến trình .NET vẫn `Up`. **`/health` nông** chỉ kiểm tra tiến trình Kestrel còn phản hồi nên báo `200 Healthy` giả. Khi RabbitMQ quay lại, `RabbitMQ.Client` thực hiện **tự khôi phục kết nối** (automatic recovery) giúp hệ thống hoạt động lại bình thường. |
| **PT4** | Sửa tạm `compose.yaml`: đặt `RabbitMq__HostName: localhost` cho `grading-worker`, chạy `up -d grading-worker` (sau đó sửa lại `rabbitmq`) | Worker sẽ cố kết nối vào chính container của nó thay vì RabbitMQ và sẽ bị lỗi/thoát. | `docker compose ps -a` cho thấy `edusubmit-dtc245200124-grading-worker-1` trạng thái **`Exited (139)`**. Log ghi: `BrokerUnreachableException` → `Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Sau khi sửa lại `rabbitmq`, worker khởi động bình thường. | ![](anh/PT4.png) | **Trong container, `localhost` (`127.0.0.1`) là chính nó**, không phải máy thật hay container khác. Không có dịch vụ RabbitMQ nào lắng nghe cổng 5672 bên trong `grading-worker` nên kết nối lần đầu thất bại ngay khi khởi động; ngoại lệ không được bắt khiến tiến trình thoát với mã **`Exited (139)`**. Trong Docker Compose phải gọi nhau bằng **tên service** (`rabbitmq`) để DNS nội bộ phân giải đúng địa chỉ IP. |

## 5. Kết quả quan sát bổ sung (OpsDemo)

- **Cấu hình phân lớp (`GET /api/config`):**
  - Mặc định (`appsettings.json`): `"runMode": "appsettings.json"`
  - Biến môi trường (`DEMO_RunMode=bien-moi-truong`): `"runMode": "bien-moi-truong"`
  - Dòng lệnh (`--RunMode=dong-lenh`): `"runMode": "dong-lenh"`
  - Docker Compose (`compose.yaml`): `"runMode": "docker-compose"`
- **Thử nghiệm retry khác:**
  - Ca 7–8 (`slow 3000 ms × 1`): vượt `AttemptTimeout` 2 s -> thử lại -> `HTTP 200` sau `3143 ms`.
  - Ca 9–10 (`fail × 10`): hết 3 lần thử lại -> `HTTP 503` sau `3476 ms`, `"error": "Da thu toi da 4 lan"`.
- **Health check 2 mức (khi `docker compose stop backendworker`):**
  - `GET :5000/health` → `Healthy [HTTP 200]`
  - `GET :5000/health/ready` → `Unhealthy [HTTP 503]`
- **Dừng êm (`stop`) so với giết ngay (`kill`):**
  - `docker compose stop backendworker` → gửi `SIGTERM`, chạy `StopAsync`: `[dtc245200124] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 3 task. Tam biet!`, mã thoát **`Exited (0)`**.
  - `docker compose kill backendworker` → gửi `SIGKILL`, không chạy `StopAsync`, mã thoát **`Exited (137)`**.

## 6. Xác minh cuối cùng sau build

- Ngày xác minh: `30/12/2026`.
- Cả hai solution `.slnx` đều build thành công, không có warning và không có error.
- OpsDemo compose: `opsdemo-dtc245200124-backendworker-1` và `opsdemo-dtc245200124-webapi-1` đều `Up (healthy)`; `GET /api/status` trả `"student": "dtc245200124"` và `GET /api/config` trả `"runMode": "docker-compose"`.
- EduSubmit compose: 4 container `edusubmit-dtc245200124-...` đang `Up`; RabbitMQ, Submission.Api và Notification.Api đều `healthy`.
- Bài nộp xác minh mới: `12411`, trạng thái ban đầu `Processing`, sau ~2 giây Notification.Api trả trạng thái `Graded`, `"studentId": "dtc245200124"`, `"score": 6`.

## 7. Trả lời 3 câu giải thích

### Câu 1: Image và container khác nhau thế nào? Minh họa bằng `docker images` và `docker compose ps` trên máy em

- **Image** là bản thiết kế **tĩnh, chỉ đọc** (tương tự `class` trong C#), chứa runtime và mã đã publish. **Container** là một thực thể **đang chạy** (hoặc đã dừng) được tạo từ image (tương tự `new` trong C#). Khi sửa code phải build lại image rồi tạo lại container (`docker compose up -d --build`).
- Kết quả thật của `docker images` trên máy:

```text
edusubmit-dtc245200124-notification-api:latest   342MB
edusubmit-dtc245200124-submission-api:latest     342MB
edusubmit-dtc245200124-grading-worker:latest     302MB
mcr.microsoft.com/dotnet/sdk:10.0                1.3GB
mcr.microsoft.com/dotnet/aspnet:10.0             342MB
mcr.microsoft.com/dotnet/runtime:10.0            301MB
rabbitmq:3-management                            392MB
```

*(Dockerfile 2 giai đoạn giúp image chạy nhỏ hơn ~4 lần so với SDK 1,3 GB: 342 MB cho API và 302 MB cho worker.)*

- Kết quả thật của `docker compose ps` trong `EduSubmitCompose`:

```text
NAME                                        IMAGE                                     COMMAND                  SERVICE            CREATED          STATUS                    PORTS
edusubmit-dtc245200124-grading-worker-1     edusubmit-dtc245200124-grading-worker     "dotnet Grading.Work…"   grading-worker     54 seconds ago   Up 41 seconds
edusubmit-dtc245200124-notification-api-1   edusubmit-dtc245200124-notification-api   "dotnet Notification…"   notification-api   54 seconds ago   Up 41 seconds (healthy)   0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200124-rabbitmq-1           rabbitmq:3-management                     "docker-entrypoint.s…"   rabbitmq           54 seconds ago   Up 53 seconds (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc245200124-submission-api-1     edusubmit-dtc245200124-submission-api     "dotnet Submission.A…"   submission-api     54 seconds ago   Up 41 seconds (healthy)   0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
```

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`? Dẫn ảnh PT4

- Mỗi container có không gian mạng riêng, nên bên trong container **`localhost` (`127.0.0.1`) trỏ về chính container đó**, không trỏ sang container RabbitMQ hay máy thật.
- Khi đặt tên service là `rabbitmq`, Docker Compose tự tạo DNS nội bộ trong mạng `edusubmit-dtc245200124_default` để phân giải tên `rabbitmq` thành IP của container RabbitMQ.
- Dẫn chứng ở **[PT4.png](anh/PT4.png)**: khi sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker`, container bị thoát ngay **`Exited (139)`** với lỗi `Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`.

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào? Số task và mã job thật trên máy em

- Đó là dạng lỗi **Omission – bỏ sót khi gửi (send-omission)** theo phân loại Tanenbaum, kết hợp với việc client tự **thử lại POST** khi không nhận được phản hồi thành công (HTTP 500).
- **`Idempotency-Key`** giúp biến thao tác `POST` trở nên **lũy đẳng**: client gắn một khóa duy nhất cho mỗi yêu cầu; server lưu kết quả đã xử lý theo khóa đó. Khi gặp lại cùng khóa (`TRUNG KHOA`), server không tạo task mới mà trả lại kết quả cũ (`replay: true`).
- Số liệu thật trên máy (`MSSV = dtc245200124`):
  - **PT1a (không có khóa):** `jobId = 12401` tạo trùng **`task #1`** (giả lập mất phản hồi HTTP 500) và **`task #2`** (lần thử lại sau `810 ms`, trả `201`).
  - **PT1b (có `Idempotency-Key: dtc245200124-bai-01`):** `jobId = 12402` tạo duy nhất **`task #3`**; lần thử lại gặp trùng khóa, trả `200` với `replay: true`.
  - Kết quả `GET /api/tasks`: **`count: 3`** (`task #1`, `task #2` cùng `jobId: 12401`; `task #3` thuộc `jobId: 12402`).
