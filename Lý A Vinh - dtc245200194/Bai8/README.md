# Bài 8 – Vận hành hệ thống phân tán (OpsDemo & EduSubmitCompose)

- **MSSV:** `dtc245200194`
- **Mã job / bài nộp bắt đầu từ:** `19401` (`0194 × 100 + 1`)
- **Tag log:** `[dtc245200194]`

## 1. Cấu trúc thư mục

```text
Bai8\
├── OpsDemo\
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http
│   └── src\
│       ├── Shared\StudentInfo.cs
│       ├── WebApi\ (Program.cs, WebApi.csproj, appsettings.json, Dockerfile, Properties\launchSettings.json)
│       └── BackendWorker\ (Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile, Properties\launchSettings.json)
├── EduSubmitCompose\
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml
│   ├── .env
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http
│   ├── docker\ (Submission.Api.Dockerfile, Notification.Api.Dockerfile, Grading.Worker.Dockerfile, Submission.RealtimeClient.Dockerfile)
│   └── src\
│       ├── EduSubmit.Contracts\ (StudentInfo.cs, Messages.cs)
│       ├── Submission.Api\ (đã áp dụng Bước E2: --health, /health, return 0;, MachineName)
│       ├── Notification.Api\ (đã áp dụng Bước E2: --health, /health, return 0;, machine)
│       ├── Grading.Worker\
│       └── Submission.RealtimeClient\
├── anh\
└── README.md
```

## 2. Danh sách ảnh cần chụp (lưu vào thư mục `anh\`)

| Ảnh | Bước | Nội dung cần thấy |
|---|---|---|
| `B1.png` | O3 | 2 terminal `dotnet run` (`BackendWorker`, `WebApi`) và phản hồi ca 4 (`200`, `"student":"dtc245200194"`) |
| `B2.png` | O8 | `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-dtc245200194-...` và phản hồi ca 3 có `"runMode":"docker-compose"` |
| `B3.png` | O9 | Phản hồi ca 6 (`200`, `elapsedMs > 1000`) và log `docker compose logs -f webapi` có `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200194]` |
| `B4.png` | E5 | `docker compose ps` thấy 4 container `edusubmit-dtc245200194-...`, 3 `(healthy)`, cột `PORTS` |
| `B5.png` | E6 | `docker compose run --rm realtime-client` nhận điểm + trình duyệt RabbitMQ tab `Connections` có MSSV, góc phải `rabbit@rmq-dtc245200194` |
| `B6.png` | E7 | VS Code: `requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200194"`) bên phải |
| `PT1a.png` | PT1 | Phản hồi ca 13 (POST không có `Idempotency-Key`) và danh sách task ca 16 |
| `PT1b.png` | PT1 | Phản hồi ca 15 (POST có `Idempotency-Key`) và danh sách task ca 16 |
| `PT2a.png` | PT2 | Terminal máy khách `--no-deps` + tab `Queues`, hàng `edusubmit.grading.jobs` (`Ready`, `Consumers`) |
| `PT2b.png` | PT2 | Log `grading-worker` sau khi `start` lại |
| `PT3a.png` | PT3 | Phản hồi ca 9, ca 1 và bảng `docker compose ps` khi dừng RabbitMQ |
| `PT3b.png` | PT3 | Bài nộp mới sau khi bật lại RabbitMQ |
| `PT4.png` | PT4 | Dòng `RabbitMq__HostName: localhost` trong `compose.yaml` + `docker compose ps -a` + log `grading-worker` |

## 3. Kết quả kiểm thử đã chạy thật & bảng phá thử PT1–PT4

| Ca | Dự đoán (ghi trước khi chụp) | Kết quả thật quan sát được | Gợi ý giải thích (viết lại bằng lời của bạn) |
|---|---|---|---|
| **PT1a** (OpsDemo: `lose-reply` + POST không có `Idempotency-Key`) | *(Tự điền)* | `jobId: 19402` tạo ra **2 task trùng nhau** (`taskNo: 2` và `taskNo: 3`, `replay: false`) | Lỗi *send-omission*: Backend đã tạo task nhưng trả 500 giả lập mất phản hồi; `StandardResilienceHandler` mặc định retry cả POST nên tạo task thứ hai. |
| **PT1b** (OpsDemo: `lose-reply` + POST có `Idempotency-Key: dtc245200194-bai-01`) | *(Tự điền)* | `jobId: 19403` chỉ tạo **1 task duy nhất** (`taskNo: 4`, lần trả về sau có `replay: true`) | Nhờ `Idempotency-Key`, Backend nhận ra yêu cầu gửi lại và trả về kết quả cũ thay vì tạo bản ghi mới (*lũy đẳng*). |
| **PT2** (EduSubmit: dừng `grading-worker`) | *(Tự điền)* | Khi dừng worker, `realtime-client --no-deps` nộp `19403` thành công (`202 Processing`) nhưng quá 15 giây báo `Qua thoi gian cho thong bao SubmissionGraded.` Khi `start` lại worker, bài `19403` được chấm ngay (`score=8`). | *Lỗi một phần*: API và RabbitMQ vẫn chạy; job nằm an toàn trong hàng đợi bền `edusubmit.grading.jobs` và được chấm theo thứ tự khi worker sống lại. |
| **PT3** (EduSubmit: dừng `rabbitmq`) | *(Tự điền)* | *(Chạy `docker compose stop rabbitmq`, gửi ca 9 và ca 1, chụp `PT3a.png`, bật lại chờ 25–30s, nộp bài mới chụp `PT3b.png`)* | *(Nhắc tới: phụ thuộc chung, `/health` chỉ kiểm tra tiến trình API không kiểm tra RabbitMQ, có tự kết nối lại hay không)* |
| **PT4** (EduSubmit: đặt `localhost` cho worker) | *(Tự điền)* | *(Sửa tạm `RabbitMq__HostName: localhost` trong `compose.yaml`, `docker compose up -d`, chờ ~5s, `docker compose ps -a` + `logs grading-worker`, chụp `PT4.png`)* | *(Nhắc tới: `localhost` trong container là chính container đó, không phải RabbitMQ; phải gọi bằng tên service `rabbitmq`)* |

> **Quan trọng:** Sau khi chụp xong `PT4.png`, nhớ sửa lại `RabbitMq__HostName: rabbitmq` trong `EduSubmitCompose\compose.yaml`.
