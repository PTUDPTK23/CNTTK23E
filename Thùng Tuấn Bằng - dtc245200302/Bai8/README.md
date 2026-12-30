# Bài 8 – Vận hành hệ thống phân tán (Docker Compose, quan sát và xử lý lỗi)

- **Họ và tên:** *(điền họ tên)*
- **MSSV:** `dtc245200302`

## Trước khi chạy: sửa MSSV cho khớp

> Đã cập nhật đồng bộ `dtc245200302` ở cả 6 tệp (mã job / bài nộp bắt đầu từ `30201`).

---

## 1. Bảng ảnh các bước bắt buộc (B1–B6)

| Ảnh | Bước | Yêu cầu trong ảnh | Trạng thái |
| --- | --- | --- | --- |
| `anh/B1.png` | OpsDemo – O3 | 2 cửa sổ `dotnet run` (BackendWorker, WebApi) + phản hồi ca 4 (`200`, `"student":"<MSSV>"`) | `[ ]` |
| `anh/B2.png` | OpsDemo – O8 | `docker compose ps` thấy 2 container `opsdemo-<MSSV>-...` `(healthy)` + ca 3 `"runMode":"docker-compose"` | `[ ]` |
| `anh/B3.png` | OpsDemo – O9 | Ca 6 (`200`, `elapsedMs > 1000`) + `docker compose logs -f webapi` thấy `Thu lai lan 1`, `Thu lai lan 2` mang `[MSSV]` | `[ ]` |
| `anh/B4.png` | EduSubmit – E5 | `docker compose ps` đủ 4 container `edusubmit-<MSSV>-...`, 3 `(healthy)`, cột `PORTS` | `[ ]` |
| `anh/B5.png` | EduSubmit – E6 | `docker compose run --rm realtime-client` nhận điểm + trang quản trị RabbitMQ tab Connections (`rabbit@rmq-<MSSV>`) | `[ ]` |
| `anh/B6.png` | EduSubmit – E7 | VS Code: trái `requests.http`, phải phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"<MSSV>"`) | `[ ]` |

---

## 2. Bảng phá thử PT1–PT4

> **Lưu ý chấm điểm:** Với mỗi ca, hãy ghi cột **Dự đoán** *trước khi* chạy thao tác. Sau khi chạy và chụp ảnh, điền **Kết quả thấy** và **Giải thích** bằng số liệu, mã job/bài nộp và tên container thật trên máy của bạn.

| Ca | Thao tác | Dự đoán (viết TRƯỚC khi chạy) | Kết quả thấy | Ảnh | Giải thích (vì sao) |
| --- | --- | --- | --- | --- | --- |
| **PT1** | OpsDemo `lose-reply`: ca 12–13 (không khóa) rồi ca 14–15 (có `Idempotency-Key`), kiểm tra ca 16 | *(Tự điền trước khi chạy)* | *(Dán kết quả thật: mã job, task #1, #2, #3, `count`)* | `![](anh/PT1a.png)`<br>`![](anh/PT1b.png)` | *(Nhắc tới: bỏ sót khi gửi / send-omission, thử lại POST, `Idempotency-Key`, lũy đẳng, khóa cũ trả kết quả cũ)* |
| **PT2** | Dừng `grading-worker`, chạy `docker compose run --rm --no-deps realtime-client`, gửi ca 4 thêm 2 lần, kiểm tra tab Queues, rồi `docker compose start grading-worker` | *(Tự điền trước khi chạy)* | *(Dán kết quả thật: Ready/Consumers, mã bài nộp và giờ chấm)* | `![](anh/PT2a.png)`<br>`![](anh/PT2b.png)` | *(Nhắc tới: lỗi một phần, thành phần còn chạy, hàng đợi bền / durable, bài không mất, thứ tự chấm)* |
| **PT3** | Dừng `rabbitmq`, gửi ca 9 và ca 1, xem `docker compose ps`, rồi `docker compose start rabbitmq` và nộp bài mới | *(Tự điền trước khi chạy)* | *(Dán kết quả thật: mã lỗi ca 9, ca 1, trạng thái container, bài nộp mới)* | `![](anh/PT3a.png)`<br>`![](anh/PT3b.png)` | *(Nhắc tới: phụ thuộc chung, `/health` nông không kiểm tra RabbitMQ, tự khôi phục kết nối, bài nộp khi tắt)* |
| **PT4** | Sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker`, `docker compose up -d`, xem `ps -a` và `logs` (sau đó sửa lại `rabbitmq`) | *(Tự điền trước khi chạy)* | *(Dán kết quả thật: `Exited (...)`, log `Connection failed, host 127.0.0.1:5672`)* | `![](anh/PT4.png)` | *(Nhắc tới: `localhost` trong container là chính nó, vì sao Bài 7 chạy được với `localhost`, DNS tên service `rabbitmq`)* |

---

## 3. Ba câu giải thích (trả lời bằng số liệu và mã bài nộp thật)

### Câu 1: Image và container khác nhau thế nào?
Dùng kết quả thật của 2 lệnh `docker images` và `docker compose ps` trên máy em để minh họa.

```text
# Dán kết quả docker images và docker compose ps ở đây
```

*(Trả lời ngắn gọn: image là gói chỉ đọc / giống `class`, container là bản đang chạy / giống `new`; sửa code phải build lại image bằng `docker compose up -d --build`.)*

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`?
Dẫn ảnh `anh/PT4.png` và log thật khi đặt `localhost`.

*(Trả lời của bạn)*

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào?
Nêu số task và mã job thật trên máy em.

*(Trả lời của bạn)*

---

## 4. Hướng dẫn chạy nhanh (Windows PowerShell)

### Phần 2 – OpsDemo
```powershell
cd OpsDemo
dotnet build OpsDemo.slnx

# Chạy Docker Compose (từ Bước O8–O11)
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
# ... test requests.http (ca 1–18), làm PT1 ...
docker compose down
```

### Phần 3 – EduSubmitCompose
```powershell
# Đảm bảo đã xóa RabbitMQ chạy tay của Bài 7 (nếu có)
docker rm -f edusubmit-rabbitmq

cd ..\EduSubmitCompose
dotnet build EventDrivenNotificationSystem.slnx

docker compose --profile client build
docker compose up -d
docker compose ps

# Chạy máy khách trong container (Bước E6)
docker compose run --rm realtime-client

# ... test requests.http (ca 1–9), làm PT2–PT4 ...
# Nhớ sửa RabbitMq__HostName về lại "rabbitmq" sau PT4!
docker compose down
```
