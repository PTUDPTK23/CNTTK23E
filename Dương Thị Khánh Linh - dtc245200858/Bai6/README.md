# Bài 6 — Hàng đợi, RabbitMQ và Worker Service

**Sinh viên:** Dương Thị Khánh Linh · **MSSV:** dtc245200858 · **Lớp:** CNTTK23E

Tài liệu đối chiếu: `E:\Bai6_Hang-doi-RabbitMQ-Worker_Bai-giang.pdf`, bài giảng TS. Dương Thu Mây. Yêu cầu kiểm tra bổ sung của sinh viên (đặc biệt thiếu `answerText` phải trả 400) được áp dụng khi có ví dụ scaffold trong slide chưa kiểm tra trường này.

## Chạy

Yêu cầu .NET 10 SDK và Docker Desktop. RabbitMQ Management: `docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management` (guest/guest). Mở `TaskQueueDemo/TaskQueueDemo.slnx` hoặc `AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx`. API chạy tại `http://localhost:5000`; ca REST ở `AsyncQueueSubmissionSystem/requests.http`.

## Phần 1 — TaskQueueDemo

`Messaging.Contracts` định nghĩa `QueueNames.TaskQueue = "demo.task.queue"` và `TaskMessage`. `MessageSender` gửi JSON UTF-8 persistent vào default exchange; chạy mặc định gửi 5 việc, đối số `tam-thoi` thử nack/requeue, `hong` gửi JSON hỏng, số thứ hai nhận priority 1..3. `TaskProcessor` là `BackgroundService`, dùng QoS/prefetch 1 và manual ack: JSON lỗi bị nack bỏ, lỗi tạm ở lần giao đầu nack requeue, xử lý thành công mới ack. Khi dừng host, worker ghi tổng việc đã xử lý và nack.

Kiểm chứng thật: RabbitMQ 3-management chạy trong Docker; gửi 5 việc khi chưa có consumer cho `Ready=5`, `Unacked=0`. Bật worker thì cả 5 được xử lý, ACK và queue về 0. Gửi `tam-thoi 2` ghi nhận một redelivery rồi xử lý thành công. Gửi `hong` bị loại, không requeue. Log kiểm chứng: `anh/taskqueue-sender-worker.txt`.

## Phần 2 — EduSubmit

API cấp ID từ 1001, lưu trạng thái ban đầu trong `ConcurrentDictionary`, publish `GradingJobMessage` persistent vào `edusubmit.grading.jobs`. Worker chấm theo `AnswerText.Trim().Length`: từ 80 ký tự: 10; từ 40: 8; từ 12: 6; ngắn hơn: 3. Chỉ ACK sau khi chấm xong. `GRADING_AUTO_ACK=true` chỉ dùng để tái hiện phá thử; mặc định là `false`. Worker chỉ in điểm, không gửi kết quả ngược về API; theo phạm vi Bài 6, trạng thái vẫn là `Processing` sau khi chấm. Luồng cập nhật kết quả thuộc phần mở rộng/Bài 7.


### Cơ chế tin cậy RabbitMQ trong mã nguồn

| Thành phần | Queue durable | Message persistent | Prefetch | Xác nhận |
|---|---|---|---|---|
| TaskQueueDemo sender/worker | `QueueDeclareAsync(durable: true)` | `BasicProperties.Persistent = true` | `Worker:PrefetchCount`, mặc định 1 | `autoAck: false`; JSON lỗi NACK bỏ, lỗi tạm NACK requeue, thành công ACK |
| EduSubmit API/worker | API và worker cùng khai báo `edusubmit.grading.jobs` durable | Publisher đặt `Persistent = true` | `BasicQosAsync(0, 1, false)` | Worker mặc định `autoAck=false`, ACK sau khi chấm; `GRADING_AUTO_ACK=true` chỉ bật khi làm PT5 |

Các thiết lập này tách việc gửi/nhận, giữ job khi worker ngừng, giới hạn số job đang xử lý chưa ACK và cho broker giao lại nếu worker bị dừng giữa chừng.
### Vì sao trả 202 Accepted?

API đã nhận và xếp việc nhưng chưa có kết quả chấm tại thời điểm trả lời. `200 OK` biểu thị tác vụ đã xử lý và có kết quả; `201 Created` phù hợp khi tài nguyên đã được tạo hoàn tất. `202 Accepted` kèm `Location`/`statusUrl` báo client hỏi trạng thái sau.

### Luồng 5 bước

```text
Sinh viên -> Submission.Api -> RabbitMQ -> Grading.Worker -> ACK
   POST       cấp ID, 202      publish       nhận và chấm     broker xóa
```

`Ready` là số message đang chờ consumer; `Unacked` là message đã giao nhưng chưa ACK/NACK. Khi worker bận, Unacked tăng; khi worker tắt trước ACK, broker đưa message trở lại Ready và worker khác có thể nhận với cờ `Redelivered`. RabbitMQ Management: `http://localhost:15672`.

### BT2 — 3 competing consumers, 10 bài chạy thật

| Worker | Submission được chấm | Số bài |
|---|---|---:|
| W1 | 1002, 1005, 1008 | 3 |
| W2 | 1001, 1004, 1007, 1010 | 4 |
| W3 | 1003, 1006, 1009 | 3 |
| **Tổng** | **1001–1010, không trùng** | **10** |

RabbitMQ giao từng message cho một consumer sẵn sàng; các worker cạnh tranh cùng một queue nên không cố định worker nào nhận bài nào. Kết quả xác nhận tổng Ready/Unacked cuối là 0/0, ba consumer. Log đầy đủ: `anh/edusubmit-3-worker-bt2.txt`.

### BT4 — Notification.Worker

Nếu Notification.Worker cùng nghe queue grading, nó cạnh tranh với Grading.Worker; mỗi message chỉ được giao cho một bên nên có bài không được chấm. Muốn cả hai dịch vụ nhận bản sao sự kiện, dùng fanout exchange với queue riêng cho từng consumer (Bài 7).

### Phá thử (kết quả trên Docker/RabbitMQ thật)

| Ca | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1 | POST thiếu `answerText` | 400 | **400 Bad Request** | API validate trước khi publish, không tạo job. | ![PT1](./anh/PT1.png) |
| PT2 | Gửi JSON hỏng | 400 | **400 Bad Request** | Lỗi parse không vào queue. | ![PT2](./anh/PT2.png) |
| PT3 | Dừng RabbitMQ rồi POST hợp lệ | 500 | **500 Internal Server Error**, `AlreadyClosedException` với API đã có kết nối | API không mở được channel/publish; broker được khởi động lại sau thử nghiệm. | ![PT3](./anh/PT3.png) |
| PT4 | Khai báo queue durable hiện có bằng `durable:false` | Lỗi channel/400 | **400 Bad Request**, `inequivalent arg 'durable'` | RabbitMQ không cho đổi thuộc tính queue đã tồn tại. | ![PT4](./anh/PT4.png) |
| PT5 | `autoAck=true`, dừng worker giữa lúc chấm | Message bị mất | **Cần chụp lại**: lần chụp tự động bị màn hình đen; `anh/autoack-worker.log` chỉ xác nhận worker bật autoAck, chưa đủ chứng minh trạng thái Ready/Unacked. | Broker xác nhận ngay khi giao vì auto-ack. | ![PT5](./anh/PT5.png) |
| PT6 | `autoAck=false`, dừng W1 trước ACK | Message quay lại queue | **Đã tái hiện**: W2 ghi `GIAO LAI`, chấm và ACK; cuối Ready=0/Unacked=0 | Manual ACK giữ message tới khi xử lý xong. | ![PT6](./anh/PT6.png) |
| PT7 | Dừng Grading.Worker rồi POST hợp lệ | 202, Ready tăng | **202**, Ready=1/Unacked=0; bật W1 lại chấm submission 1014 | Durable/persistent job chờ consumer trở lại. | ![PT7](./anh/PT7.png) |

REST log: `anh/edusubmit-rest-verification.txt`; broker dừng: `anh/broker-off-verification.txt`; queue mismatch: `anh/durable-false-verification.txt`; auto-ack: `anh/autoack-worker.log`; redelivery: `anh/redelivery-W1.log`, `anh/redelivery-W2.log`.

## Minh chứng

Log build, queue, REST và worker nằm trong `./anh/*.txt`. PT1, PT2 và PT4 hiện có ảnh thật. Các ảnh PT3, PT5–PT7, CD1 và CD2 còn phải chụp trên desktop Windows đang chạy ứng dụng; ảnh PT3/PT5 thử chụp từ desktop không khả dụng đã bị loại vì là ảnh đen. Chạy `./anh/capture-pt.ps1 PTn` cho PT1–PT7 khi RabbitMQ/API sẵn sàng, hoặc chạy `./anh/capture-cd.ps1 CD1` hoặc `./anh/capture-cd.ps1 CD2`; script lưu ảnh desktop vào `Bai6/anh/`. Có thể dùng `Win + Shift + S` thay thế. Với CD1 mở các terminal ứng dụng; với CD2 mở `http://localhost:15672/#/queues`.

Danh sách placeholder cần hoàn tất trước khi nộp (ảnh thiếu không phải minh chứng):

- ![CD1 — terminal các project đang chạy](./anh/CD1.png)
- ![CD2 — RabbitMQ Queues với Ready/Unacked](./anh/CD2.png)
- ![RabbitMQ Ready](./anh/buoc1-rabbitmq-ready.png)
- ![Build](./anh/buoc2-build.png)
- ![Task queue sender và worker](./anh/taskqueue-sender-worker.png)
- ![EduSubmit 202](./anh/edusubmit-202-ready.png)
- ![Worker chấm](./anh/edusubmit-worker-cham.png)
- ![Ba worker BT2](./anh/edusubmit-3-worker-bt2.png)
- ![Giao lại BT3](./anh/edusubmit-giao-lai-bt3.png)
