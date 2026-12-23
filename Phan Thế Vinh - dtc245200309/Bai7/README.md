# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

- **Họ và tên:** Phan Thế Vinh
- **MSSV:** `dtc245200309`
- **Lớp:** CNTTK23E
- **Nhánh Git:** `bai7-dtc245200309`

---

## 1. Cấu trúc thư mục

- `PubSubDemo/`: Solution minh họa mô hình Publish/Subscribe với topic exchange `demo.events` gồm 3 project (`EventContracts`, `EventPublisher`, `EventSubscriber`).
- `EventDrivenNotificationSystem/`: Solution hệ thống nộp bài EduSubmit gồm 5 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `Notification.Api`, `Submission.RealtimeClient`) và tệp kiểm thử `requests.http`.
- `anh/`: Ảnh minh chứng `B1.png`, `B2.png`, `B3.png`.

---

## 2. Nội dung thực hiện và kết quả kiểm thử

### 2.1. Chuẩn bị môi trường (`B0`)
- Chạy RabbitMQ trong Docker với tên container `edusubmit-rabbitmq` và hostname `rmq-dtc245200309` (cổng `5672` và `15672`).
- Kiểm tra trang quản trị `http://localhost:15672` hiển thị đúng node `rabbit@rmq-dtc245200309` (`P0-1`, `P0-2` đạt).

### 2.2. Phần 2 – `PubSubDemo` (`P1–P7`)
- **P1:** Tạo solution `PubSubDemo` với 3 project (`EventContracts`, `EventPublisher`, `EventSubscriber`), cài gói `RabbitMQ.Client` `7.2.2`, build `0 Error(s)`.
- **P2:** Khai báo `StudentInfo` (`Mssv = "dtc245200309"`, tiền tố `EVT-0309-...`) và `EventContracts` (`demo.events`, 5 routing key, record `DemoEvent`); kiểm thử `P2-1..P2-3` đạt.
- **P3:** `EventPublisher` kết nối RabbitMQ (`EventPublisher-dtc245200309`) và khai báo topic exchange `demo.events` (`durable: true`); kiểm thử `P3-1..P3-4` đạt (đổi tạm sang `Fanout` trả lỗi `406 PRECONDITION_FAILED`). Riêng ca `P3-5` (dừng container RabbitMQ) chưa chạy nhằm giữ nguyên container `edusubmit-rabbitmq` đang hoạt động.
- **P4:** `EventPublisher` phát 5 sự kiện với mã `EVT-0309-...`; kiểm thử `P4-1..P4-2` đạt (khi chưa có hàng đợi đăng ký thì sự kiện không được giữ lại trên exchange).
- **P5:** `EventSubscriber` tạo hàng đợi riêng (`exclusive: true`, `autoDelete: true`) và bind theo mẫu; kiểm thử `P5-1..P5-4` đạt (`demo.subscriber.order.star` Ready `3`, `demo.subscriber.hash` Ready `5`, thoát subscriber thì hàng đợi tự xóa).
- **P6:** `EventSubscriber` nhận sự kiện và gửi `BasicAckAsync` sau khi xử lý; kiểm thử `P6-1..P6-5` đạt (`order.*` nhận 3, `user.*` nhận 2, `#` nhận 5, cùng `EventId` là bản sao, `demo.events` có đủ 3 binding `#`, `order.*`, `user.*`).
- **P7:** Bổ sung chống xử lý trùng bằng `ConcurrentDictionary` trong `EventSubscriber` và các chế độ phát (`all`, `dup`, `v2`, routing key tùy chọn) trong `EventPublisher`; kiểm thử `P7-1..P7-3` đạt (lần 2 trùng `EventId` in `Bo qua trung lap`, sự kiện `v2` có thêm `Priority` vẫn đọc được không lỗi, mở thêm subscriber thứ hai cùng mẫu `order.*` báo `405 RESOURCE_LOCKED`).

### 2.3. Phần 3 – `EventDrivenNotificationSystem` (`E1–E4`)
- **E1:** Tạo solution `EventDrivenNotificationSystem` gồm 5 project, cấu hình cổng `5200` (`Submission.Api`), `5300` (`Notification.Api`), cài gói `RabbitMQ.Client` `7.2.2` và `Microsoft.AspNetCore.SignalR.Client` `10.0.15`, build `0 Error(s)`.
- **E2:** Tạo `StudentInfo.cs` (`dtc245200309`, `SubmissionIdBase = 30900` → mã bài nộp đầu tiên `30901`) và `Messages.cs` (`MessagingNames` và các record hợp đồng chung), build `0 Error(s)`.
- **E3:** Hoàn thiện `Submission.Api` (cổng `5200`, `POST /api/submissions` trả `202 Accepted` với `submissionId: 30901` và đẩy job vào hàng đợi `edusubmit.grading.jobs`) cùng tệp `requests.http` (`@id = 30901`, `studentId = "dtc245200309"`); kiểm thử `E3-1..E3-6` đạt (`200`, `202`, `200 Processing`, `404`, `400`, hàng đợi Ready `1`).
- **E4:** Hoàn thiện `Grading.Worker` nhận job từ `edusubmit.grading.jobs`, chấm bài và ack; kiểm thử `E4-1..E4-2` đạt (`Da cham submission 30901: score=8`).

---

## 3. Ảnh minh chứng

### B1 – Khởi chạy RabbitMQ với hostname `rmq-dtc245200309` và trang Overview
![B1 - RabbitMQ Overview](anh/B1.png)

### B2 – Chạy đồng thời Publisher và 3 Subscriber (`order.*`, `user.*`, `#`)
![B2 - PubSubDemo 4 terminals](anh/B2.png)

### B3 – Bảng Bindings của exchange `demo.events` (3 mẫu `#`, `order.*`, `user.*`)
![B3 - demo.events Bindings](anh/B3.png)
