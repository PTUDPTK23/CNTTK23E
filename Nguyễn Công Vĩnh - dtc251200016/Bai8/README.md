# Bài 8 – Vận hành hệ thống phân tán bằng Docker Compose
## 1. Cấu trúc thư mục

```
Bai8/
├── OpsDemo/            WebApi (5000) gọi BackendWorker (5100): cấu hình, health check, retry, Idempotency-Key
├── EduSubmitCompose/   EduSubmit Bài 7 chạy bằng Docker Compose (4 Dockerfile trong docker/)
└── anh/                B1–B6, PT1a, PT1b, PT2a, PT2b, PT3a, PT3b, PT4
```

## 2. Cách chạy

OpsDemo (đứng trong `OpsDemo`):
```
docker compose up -d --build
docker compose ps
```

EduSubmit (đứng trong `EduSubmitCompose`, tắt OpsDemo trước bằng `docker compose down`):
```
docker compose --profile client build
docker compose up -d
docker compose run --rm realtime-client
```

## 3. Ảnh kết quả

| Ảnh | Nội dung |
|---|---|
| B1 | ![B1](anh/B1.png) |
| B2 | ![B2](anh/B2.png) |
| B3 | ![B3](anh/B3.png) |
| B4 | ![B4](anh/B4.png) |
| B5 | ![B5](anh/B5.png) |
| B6 | ![B6](anh/B6.png) |

## 4. Phá thử

| Ca | Thao tác | Dự đoán (viết trước khi chạy) | Kết quả thấy | Ảnh | Giải thích |
|---|---|---|---|---|---|
| PT1 | OpsDemo: bật `lose-reply`, POST không có Idempotency-Key (a) rồi có Idempotency-Key (b) | a) Không có khóa: Backend không biết là gửi lại nên làm 2 lần, có 2 task. b) Có cùng khóa: Backend nhận ra đã làm rồi nên chỉ có 1 task. | a) Job 1601 có 2 task (#1 và #2); log WebApi ghi "Thu lai lan 1 sau 887 ms. Ly do: HTTP 500", người dùng vẫn nhận 201 sau 942 ms. b) Job 1602 chỉ có 1 task (#3), phản hồi 200 có `"replay": true`. | ![PT1a](anh/PT1a.png) ![PT1b](anh/PT1b.png) | Dự đoán đúng. Đây là lỗi bỏ sót khi gửi: Backend đã làm xong nhưng phản hồi bị mất. WebApi thấy HTTP 500 nên tưởng chưa làm và gửi lại POST. Không có khóa thì Backend coi lần gửi lại là yêu cầu mới nên tạo thêm task. Có Idempotency-Key thì Backend nhận ra khóa đã gặp, trả lại kết quả cũ chứ không làm lại, nên gửi mấy lần cũng như một lần (lũy đẳng). |
| PT2 | Dừng grading-worker, nộp 3 bài, rồi bật lại | Vẫn nộp được bài nhưng 3 bài đó bị mất vì không có ai chấm. | Cả 3 bài đều nộp được: 1603, 1604, 1605 (Processing). Máy khách nộp bài 1603 chờ hết 15 giây không có điểm. Hàng đợi `edusubmit.grading.jobs` có Ready 3. Bật lại worker thì chấm lần lượt 1603 (03:49:59), 1604 (03:50:01), 1605 (03:50:03). | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) | Dự đoán sai: bài không mất. Submission.Api chỉ cần RabbitMQ, không cần worker, nên vẫn nhận bài; người dùng chỉ thấy điểm đến muộn. Đây là lỗi một phần: worker chết, các phần khác vẫn chạy. Job nằm trong hàng đợi tới khi có worker lấy ra và ack, hàng đợi lại là loại bền (durable) nên không mất. Bật lại thì worker lấy theo thứ tự vào trước ra trước, mỗi bài cách nhau 2 giây. |
| PT3 | Dừng rabbitmq, gửi ca 9 và ca 1; bật lại, nộp bài mới | Nộp bài báo lỗi, không nộp được. Hỏi /health thì API vẫn trả lời Healthy. | Ca 9 (nộp bài) trả 500, ca 1 (/health) vẫn 200 Healthy, `docker compose ps` vẫn thấy 3 dịch vụ Up. Bật lại RabbitMQ thì bài mới 1607 có điểm 8 sau 2 giây. Bài 1606 nộp lúc RabbitMQ tắt vẫn Processing mãi. | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) | Dự đoán đúng. RabbitMQ là phụ thuộc chung nên nó tắt là nộp, chấm, báo điểm đều dừng. /health chỉ hỏi tiến trình API còn sống không, không kiểm tra RabbitMQ, nên vẫn báo Healthy dù không nộp được bài. Bật lại thì worker và Notification.Api tự kết nối lại, không phải khởi động lại. Bài 1606 bị kẹt vì API ghi trạng thái Processing trước, sau đó gửi job vào hàng đợi mới lỗi, nên không có job nào để chấm. |
| PT4 | Đặt `RabbitMq__HostName: localhost` cho grading-worker | Worker không tìm thấy RabbitMQ nhưng vẫn chạy và chờ. | Container grading-worker thoát: `Exited (139)`. Log ghi `BrokerUnreachableException ... Connection failed, host 127.0.0.1:5672`, `Connection refused`. Ba container còn lại vẫn Up. Đã sửa lại `rabbitmq` sau khi chụp. | ![PT4](anh/PT4.png) | Dự đoán đúng một nửa: worker không tìm thấy RabbitMQ, nhưng nó thoát luôn chứ không chờ, vì code không bắt lỗi ở lần kết nối đầu tiên. Trong container, localhost là chính container đó, mà container worker không có RabbitMQ. Bài 7 dùng localhost vẫn chạy vì khi đó worker chạy thẳng trên máy em, RabbitMQ mở cổng 5672 ra máy. Trong compose phải gọi bằng tên service `rabbitmq`. |

## 5. Trả lời câu hỏi

**Câu 1. Image và container khác nhau thế nào?**

Image là gói chỉ đọc chứa code đã biên dịch và runtime, nằm sẵn trên đĩa, chưa chạy gì. Container là một bản đang chạy của image, có tên riêng và địa chỉ riêng. Giống như class và đối tượng tạo bằng `new`: một image tạo ra được nhiều container.

`docker images` trên máy em (trích):
```
REPOSITORY                         TAG            SIZE
edusubmit/grading-worker           bai8           302MB
mcr.microsoft.com/dotnet/sdk       10.0           1.3GB
mcr.microsoft.com/dotnet/aspnet    10.0           342MB
mcr.microsoft.com/dotnet/runtime   10.0           301MB
rabbitmq                           3-management   392MB
```

`docker compose ps` trên máy em (ảnh B4):
```
NAME                                        STATUS
edusubmit-dtc251200016-grading-worker-1     Up 8 minutes
edusubmit-dtc251200016-notification-api-1   Up 8 minutes (healthy)
edusubmit-dtc251200016-rabbitmq-1           Up 8 minutes (healthy)
edusubmit-dtc251200016-submission-api-1     Up 8 minutes (healthy)
```

Lệnh đầu liệt kê image: có tên và dung lượng, không có trạng thái chạy hay tắt. Lệnh sau liệt kê container: có trạng thái và chạy được bao lâu. Ví dụ rõ nhất là máy khách: từ một image `edusubmit/realtime-client:bai8`, em chạy `docker compose run` 3 lần thì ra 3 container khác nhau (`...-run-99e7fca0a80d`, `...-run-3545aa4383cf`, `...-run-8d9c7d4447f0`).

Image `grading-worker` chỉ 302MB trong khi SDK là 1.3GB, vì Dockerfile hai giai đoạn chỉ giữ lại phần chạy.

**Câu 2. Vì sao phải viết `RabbitMq__HostName: rabbitmq` mà không phải `localhost`?**

Trong Docker mỗi container giống như một máy riêng, nên `localhost` trong container grading-worker là chính nó, ở đó không có RabbitMQ. Docker Compose có mạng nội bộ và dịch tên service `rabbitmq` ra địa chỉ của container RabbitMQ, nên phải dùng tên này.

Ở ảnh PT4 em đổi thành `localhost`: worker cố kết nối tới `127.0.0.1:5672`, bị `Connection refused` rồi thoát với `Exited (139)`. Sửa lại thành `rabbitmq` thì chạy bình thường. Code không phải sửa dòng nào, chỉ đổi biến môi trường.

![PT4](anh/PT4.png)

**Câu 3. Ở PT1, một job thành hai task là dạng lỗi gì? Idempotency-Key sửa thế nào?**

Đó là lỗi bỏ sót khi gửi (phản hồi bị mất): Backend đã làm xong nhưng câu trả lời không về tới WebApi. WebApi tưởng hỏng nên gửi lại, vì vậy job **1601** có **2 task** (#1 và #2).

Khi gửi kèm `Idempotency-Key: dtc251200016-bai-01`, lần gửi lại mang cùng một khóa. Backend tra thấy khóa này đã xử lý rồi nên trả lại kết quả cũ (`"replay": true`), không tạo task mới. Job **1602** chỉ có **1 task** (#3).
