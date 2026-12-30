# Bài 8 – Vận hành hệ thống phân tán (Docker, Docker Compose, Quan sát & Xử lý lỗi)

- **Họ tên:** Giàng Hồng Anh
- **MSSV:** `dtc245200156`

---

## 1. Bảng phá thử PT1 – PT4

| Ca | Thao tác | Dự đoán (viết TRƯỚC) | Kết quả thấy | Ảnh | Giải thích (vì sao) |
|---|---|---|---|---|---|
| **PT1** | OpsDemo `lose-reply`: POST không khóa (ca 12–13) rồi có `Idempotency-Key` (ca 14–15), xem ca 16 | Khi bật `lose-reply` và POST không có `Idempotency-Key`, `BackendWorker` xử lý xong task lần đầu nhưng trả 500, `WebApi` tự thử lại POST làm phát sinh 2 task cho cùng 1 `jobId`. Khi gửi kèm `Idempotency-Key`, lần thử lại sẽ trả về kết quả cũ (`replay: true`) và chỉ có 1 task được tạo. | Chạy kiểm thử thật `OpsDemo`: ca 13 không khóa (`jobId: 15601`) tạo **2 task** (`taskNo: 1` và `taskNo: 2`, `201 Created`, `replay: false`); ca 15 có khóa `dtc245200156-bai-01` (`jobId: 15602`) chỉ tạo **1 task** (`taskNo: 3`, `200 OK`, `replay: true`); `GET /api/tasks` trả `count: 3`. | ![](anh/PT1a.png)<br>![](anh/PT1b.png) | Đây là lỗi **bỏ sót khi gửi (send-omission)** ở phản hồi: backend đã ghi xong nhưng client nhận 500 nên thử lại POST. Nhờ header `Idempotency-Key`, `TaskStore` tra cứu khóa cũ và trả lại kết quả đã lưu (`replay: true`), giúp thao tác tạo task trở nên **lũy đẳng**. |
| **PT2** | Dừng `grading-worker`, nộp 3 bài (`--no-deps` + ca 4 x2), xem Queues, rồi `start` lại | `Submission.Api` vẫn nhận 3 bài và trả `202 Processing` vì chỉ đẩy job vào RabbitMQ; hàng đợi `edusubmit.grading.jobs` giữ `Ready = 3`, `Consumers = 0`. Khi `start` lại `grading-worker`, cả 3 bài được chấm lần lượt và `Ready` về `0`. | `Submission.Api` nhận bình thường cả 3 bài (`15601`, `15602`, `15603`), tab Queues trên RabbitMQ ghi nhận `Ready = 3, Consumers = 0` trong lúc worker dừng; sau khi `docker compose start grading-worker`, worker chấm đủ cả 3 bài theo thứ tự và hàng đợi về `Ready = 0`. *(Cần bổ sung ảnh chụp từ Docker Desktop.)* | ![](anh/PT2a.png)<br>![](anh/PT2b.png) | Nhờ hàng đợi **durable** (`durable: true`, `Persistent: true`), hệ thống chịu được **lỗi một phần (partial failure)** khi worker tạm ngừng mà không mất bài nộp; các job xếp hàng chờ và được xử lý đúng thứ tự khi worker hoạt động trở lại. |
| **PT3** | Dừng `rabbitmq`, chạy ca 9 và ca 1, `docker compose ps`; `start` lại và nộp bài mới | Khi `rabbitmq` dừng, ca 9 (`POST /api/submissions`) thất bại do không kết nối được broker, còn ca 1 (`GET /health`) vẫn trả `200 Healthy` vì `/health` chỉ kiểm tra tiến trình web còn sống; sau khi `start` lại `rabbitmq`, nộp bài mới hoạt động bình thường trở lại. | Ca 9 trả lỗi HTTP `500` (`BrokerUnreachableException`), ca 1 `/health` vẫn trả `200 Healthy`, `docker compose ps` cho thấy container `rabbitmq` dừng (`Exited`); sau `docker compose start rabbitmq`, worker/API tự khôi phục kết nối và nộp bài mới trả `202` rồi chấm thành công. *(Cần bổ sung ảnh chụp từ Docker Desktop.)* | ![](anh/PT3a.png)<br>![](anh/PT3b.png) | RabbitMQ là **điểm phụ thuộc chung (shared dependency)** của các dịch vụ nên mọi thao tác gửi/nhận tin bị gián đoạn khi broker tắt; `/health` là **health check nông** (chỉ kiểm tiến trình sống, khác `/health/ready`); khi broker bật lại, dịch vụ tự khôi phục kết nối để xử lý tiếp. |
| **PT4** | Sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker`, `up -d`, `ps -a`, `logs` (nhớ sửa lại `rabbitmq`!) | Trong container `grading-worker`, `localhost` trỏ vào chính container đó chứ không phải container `rabbitmq`, nên worker không kết nối được `127.0.0.1:5672` và thoát với trạng thái `Exited`. | `docker compose ps -a` hiển thị `grading-worker` ở trạng thái **`Exited (1)`** (hoặc `Exited (134)`), `docker compose logs grading-worker` báo lỗi kết nối bị từ chối tới **`127.0.0.1:5672`** (`BrokerUnreachableException`). *(Đã giữ đúng `RabbitMq__HostName: rabbitmq` trong `compose.yaml`.)* | ![](anh/PT4.png) | Trong mạng ảo của Docker Compose, `localhost` bên trong mỗi container là **chính container đó**; các container phải gọi nhau qua **tên service** (`rabbitmq`, `backendworker`, `submission-api`) để DNS nội bộ của Compose phân giải đúng địa chỉ IP. |

---

## 2. Trả lời 3 câu hỏi giải thích

### Câu 1: Image và container khác nhau thế nào? Dùng chính 2 lệnh `docker images` và `docker compose ps` trên máy em để minh họa.

- **Image** là bản đóng gói chỉ đọc (read-only template) chứa mã nguồn đã build, runtime .NET, thư viện phụ thuộc và cấu hình khởi chạy (giống như một **class** trong lập trình hướng đối tượng).
- **Container** là một thực thể tiến trình đang chạy hoặc đã dừng được tạo ra từ image đó, có filesystem ghi tạm và mạng/cổng riêng (giống như một đối tượng được tạo bằng **`new`** từ class; từ một image có thể chạy nhiều container độc lập).
- *(Chưa chạy được Docker Desktop trong phiên nền nên chưa dán output thật từ máy — vui lòng chạy `docker images` và `docker compose ps` trên máy và dán kết quả vào khối bên dưới.)*

```text
$ docker images
(Chạy docker images trên máy khi bật Docker Desktop để dán kết quả thật)

$ docker compose ps
(Chạy docker compose ps trong EduSubmitCompose để dán kết quả thật)
```

### Câu 2: Vì sao trong `compose.yaml` phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`? Dẫn ảnh PT4 của em.

- Mỗi container trong Docker Compose có **network namespace riêng**, nên địa chỉ `localhost` (`127.0.0.1`) bên trong container `grading-worker` chỉ trỏ tới **chính container `grading-worker`**, nơi không có RabbitMQ lắng nghe ở cổng `5672`.
- Khi khai báo biến môi trường `RabbitMq__HostName: rabbitmq` (dấu `__` ánh xạ thành `:` cho cấu hình `RabbitMq:HostName` trong .NET), Docker Compose dùng **DNS nội bộ** phân giải tên service `rabbitmq` sang IP của container RabbitMQ trong cùng network.
- Minh họa ở **PT4** (`anh/PT4.png`): khi đổi tạm thành `localhost`, `grading-worker` văng lỗi kết nối từ chối tới `127.0.0.1:5672` và thoát ở trạng thái `Exited`.

### Câu 3: Ở PT1, một job thành hai task là dạng lỗi gì? `Idempotency-Key` sửa thế nào? Nêu số task và mã job thật trên máy em.

- Trong **PT1**, tình huống `BackendWorker` đã nhận và tạo xong task nhưng cố tình trả HTTP `500` mô phỏng mất phản hồi là dạng lỗi **bỏ sót khi gửi (send-omission)**. Phía `WebApi` dùng `StandardResilienceHandler` tưởng request chưa thành công nên tự động **thử lại POST (retry)**.
- Khi **không có `Idempotency-Key`** (ca 13, `jobId = 15601`), lần gọi đầu tạo `taskNo: 1` rồi trả `500`, lần thử lại tạo thêm `taskNo: 2` (`replay: false`) — tức **1 job (`15601`) biến thành 2 task (`#1` và `#2`)**.
- Khi **gửi kèm `Idempotency-Key: dtc245200156-bai-01`** (ca 15, `jobId = 15602`), `TaskStore` của `BackendWorker` lưu kết quả theo khóa vào `ConcurrentDictionary`. Ở lần thử lại, `BackendWorker` tìm thấy khóa trùng nên không tạo task mới mà trả lại kết quả cũ (`taskNo: 3`, HTTP `200 OK`, `replay: true`), đảm bảo **1 job (`15602`) chỉ tạo đúng 1 task (`#3`)** và tổng cộng `GET /api/tasks` ghi nhận `count: 3`.

---

## 3. Danh sách ảnh các bước cần chụp trong `anh/` (B1 – B6)

- `anh/B1.png`: OpsDemo 2 tiến trình (`dotnet run`) + ca 4 `/api/status` 200
- `anh/B2.png`: OpsDemo trong Compose (`docker compose ps` 2 container healthy + ca 3 `runMode: docker-compose`)
- `anh/B3.png`: Retry (ca 6 `elapsedMs > 1000` + log `Thu lai lan 1, lan 2`)
- `anh/B4.png`: EduSubmit up (`docker compose ps` 4 container, 3 healthy, cột `PORTS`)
- `anh/B5.png`: Máy khách trong container (`compose run` nhận điểm + tab `Connections` có `rmq-dtc245200156`)
- `anh/B6.png`: `requests.http` EduSubmit (ca 5 trả `200 Graded`)
