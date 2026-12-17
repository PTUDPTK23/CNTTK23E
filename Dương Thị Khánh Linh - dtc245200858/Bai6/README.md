# Bài 6 — Hàng đợi, RabbitMQ và Worker Service

**Sinh viên:** Dương Thị Khánh Linh · **MSSV:** dtc245200858 · **Lớp:** CNTTK23E

Tài liệu bài giảng: `E:\Bai6_Hang-doi-RabbitMQ-Worker_Bai-giang.pdf`. Nội dung dưới đây thực hiện yêu cầu bài tập và ghi riêng các kết quả môi trường kiểm chứng.

## Chạy nhanh

Cần .NET 10 SDK và RabbitMQ Management. Có thể chạy RabbitMQ bằng Docker: `docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management` (guest/guest). Mở solution từng phần và chạy worker/API theo project. API lắng nghe `http://localhost:5000`; requests nằm tại `AsyncQueueSubmissionSystem/requests.http`.

## Phần 1 — TaskQueueDemo

`Messaging.Contracts` định nghĩa `demo.task.queue` và `TaskMessage`. `MessageSender` gửi JSON UTF-8 persistent vào default exchange. Không tham số gửi 5 việc; `tam-thoi` mô phỏng lỗi tạm, `hong` gửi JSON hỏng; tham số số thứ hai nhận priority 1..3. `TaskProcessor` dùng QoS/prefetch và manual acknowledgement: dữ liệu lỗi bị nack bỏ, lỗi tạm được requeue lần đầu, xử lý xong ack.

Ví dụ: `dotnet run --project TaskQueueDemo/src/MessageSender -- tam-thoi 2`.

## Phần 2 — EduSubmit

API xác thực payload, cấp ID tăng từ 1001, lưu trạng thái và enqueue grading job. Worker chấm theo độ dài `AnswerText.Trim()` với các ngưỡng 80/40/12 ký tự tương ứng 10/8/6 điểm, dưới 12 là 3 điểm. `requests.http` gồm các ca hợp lệ, priority sai, thiếu answerText, JSON sai, trạng thái có/không có.

### Vì sao trả 202 Accepted?

Request được nhận và xếp hàng nhưng công việc chấm chưa hoàn tất. `200 OK` thường biểu thị xử lý đồng bộ đã có kết quả; `201 Created` phù hợp khi endpoint đã tạo tài nguyên có thể định danh như kết quả cuối cùng. Ở đây phản hồi 202 kèm Location/statusUrl để client hỏi trạng thái.

### Luồng xử lý

```text
Sinh viên -> Submission.Api -> RabbitMQ -> Grading.Worker -> ACK
     1             2                3              4          5
```

`Ready` là số message đang chờ consumer nhận. `Unacked` là message đã giao cho worker nhưng chưa ACK/NACK; khi xử lý lâu, Unacked tăng. Management UI: `http://localhost:15672`.

### BT2 — competing consumers

| Worker | Bài được xử lý | Số bài |
|---|---|---:|
| W1 | Phân phối động từ hàng đợi | Chia sẻ tổng cộng 10 |
| W2 | Phân phối động từ hàng đợi | Chia sẻ tổng cộng 10 |
| W3 | Phân phối động từ hàng đợi | Chia sẻ tổng cộng 10 |

Ba worker cùng consume một queue nên mỗi message được giao cho một consumer tại một thời điểm (competing consumers); RabbitMQ phân phối theo consumer sẵn sàng/QoS, vì vậy không thể khẳng định trước mỗi worker nhận đúng số lượng cố định. Chạy 3 worker với `WORKER_NAME=W1/W2/W3`, gửi 10 bài rồi ghi lại số thực tế vào bảng.

### BT4 — Notification.Worker

Nếu Notification.Worker cùng nghe queue grading, nó sẽ cạnh tranh nhận message với Grading.Worker; mỗi bài có thể chỉ tới một trong hai worker, khiến một số bài không được chấm. Muốn cả hai dịch vụ nhận bản sao sự kiện, Bài 7 có thể dùng fanout exchange với queue riêng cho từng consumer.

### Phá thử

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| POST thiếu `answerText` | 400 | Chưa chạy (RabbitMQ/Docker CLI không khả dụng trong phiên) | API validate trước khi publish. |
| Gửi JSON hỏng | 400 | Chưa chạy | JSON parse lỗi được chuyển thành Bad Request. |
| Tắt RabbitMQ rồi POST hợp lệ | 500 | Chưa chạy | Publisher không kết nối được broker (`BrokerUnreachableException`). |
| Khai báo cùng queue bằng `durable:false` sau khi đã durable | Channel lỗi | Chưa chạy | RabbitMQ báo PRECONDITION_FAILED do thuộc tính queue không khớp. |
| `autoAck:true`, dừng worker khi đang xử lý | Mất message đã giao | Chưa chạy | Broker coi message đã xác nhận trước khi xử lý xong. |

## Minh chứng ảnh

Trong môi trường headless, ảnh chưa được chụp. Chạy `./capture-steps.ps1` trên desktop hoặc dùng `Win + Shift + S`, lưu đúng tên dưới `anh/`:

- ![RabbitMQ Ready](./anh/buoc1-rabbitmq-ready.png)
- ![Build](./anh/buoc2-build.png)
- ![Task queue sender và worker](./anh/taskqueue-sender-worker.png)
- ![EduSubmit 202](./anh/edusubmit-202-ready.png)
- ![Worker chấm](./anh/edusubmit-worker-cham.png)
- ![Ba worker BT2](./anh/edusubmit-3-worker-bt2.png)
- ![Giao lại BT3](./anh/edusubmit-giao-lai-bt3.png)
