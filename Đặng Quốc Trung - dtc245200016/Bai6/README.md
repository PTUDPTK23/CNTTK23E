# Bài 6 – RabbitMQ và Worker Service

## 1. Thông tin sinh viên

- Họ tên: **Đặng Quốc Trung**
- MSSV: **dtc245200016**
- Lớp: **CNTT K23E**
- Nhánh nộp lại: `bai6-nop-lai-dtc245200016`
- Commit phiên bản code đã chạy trong bộ ảnh: **`47c3b7bf`**
- Quy định áp dụng: `upstream/main@00298b36`, mục “Bài 6: RabbitMQ và Worker Service”, cập nhật ngày 17/12/2026.

README mới của giảng viên yêu cầu đúng bốn project dưới đây. Hai thư mục `Messaging.Contracts` và `EduSubmit.Contracts` chỉ chứa tệp mã nguồn dùng chung được liên kết vào project, không có `.csproj` riêng.

| Project bắt buộc | Vai trò |
|---|---|
| `MessageSender` | Gửi công việc JSON vào `demo.task.queue`. |
| `TaskProcessor` | Worker nhận công việc, xử lý và manual ACK. |
| `Submission.Api` | Nhận REST request, publish bài nộp vào RabbitMQ và trả HTTP 202. |
| `Grading.Worker` | Nhận bài từ `edusubmit.grading.jobs`, chấm điểm và ACK. |

Số project thực tế trong Bài 6: **4**.

## 2. Build và chạy

### Khởi động RabbitMQ

```powershell
$env:Path += ";C:\Program Files\Docker\Docker\resources\bin"
docker run -d --name edusubmit-rabbitmq --rm `
  -p 127.0.0.1:5672:5672 `
  -p 127.0.0.1:15672:15672 `
  rabbitmq:3-management
```

Trang quản trị: <http://localhost:15672>, tài khoản cục bộ `guest / guest`.

### Build hai solution

```powershell
dotnet build .\TaskQueueDemo\TaskQueueDemo.slnx
dotnet build .\AsyncQueueSubmissionSystem\AsyncQueueSubmissionSystem.slnx
```

Kết quả kiểm tra cuối: cả hai solution **0 warning, 0 error**.

### Chạy MessageSender và TaskProcessor

Terminal 1:

```powershell
dotnet run --project .\TaskQueueDemo\src\TaskProcessor
```

Terminal 2:

```powershell
dotnet run --project .\TaskQueueDemo\src\MessageSender -- 3 CD1-chay-dung 1
```

### Chạy Submission.Api và Grading.Worker

Terminal 1:

```powershell
dotnet run --project .\AsyncQueueSubmissionSystem\src\Submission.Api
```

Terminal 2:

```powershell
dotnet run --project .\AsyncQueueSubmissionSystem\src\Grading.Worker
```

API chạy tại <http://localhost:5000>. Tệp [requests.http](AsyncQueueSubmissionSystem/requests.http) có **16 ca**, mỗi ca đều có dòng `# Mong đợi: ...`. Lượt kiểm thử cuối đạt **16/16 PASS** với các mã `200`, `202`, `400`, `404` và `500` đúng từng trường hợp.

## 3. Ba câu giải thích

### Câu 1 – Vì sao API trả HTTP 202 Accepted?

API chỉ xác nhận đã tiếp nhận request và publish công việc vào RabbitMQ; việc chấm điểm diễn ra sau đó trong `Grading.Worker`. Vì kết quả cuối chưa tồn tại tại thời điểm response, `202 Accepted` đúng nghĩa hơn `200 OK`. Response trả `Location: /api/submissions/{id}` để client có thể hỏi trạng thái.

### Câu 2 – Một bài nộp đi qua hệ thống như thế nào?

1. Client gửi `POST /api/submissions`.
2. `Submission.Api` tạo `submissionId`, lưu trạng thái `Processing` và publish JSON vào queue bền vững.
3. RabbitMQ giữ message ở **Ready** khi chưa giao cho consumer.
4. `Grading.Worker` nhận message; message chuyển sang **Unacked** trong lúc chấm.
5. Worker chấm xong mới gửi manual **ACK**; RabbitMQ xóa message khỏi queue.

API không chờ bước 4–5 nên worker chậm không làm thời gian trả `202` tăng theo thời gian chấm.

### Câu 3 – ACK/NACK, prefetch và giao lại bảo vệ dữ liệu ra sao?

`prefetch=1` giới hạn mỗi worker chỉ giữ một message chưa ACK, giúp chia việc công bằng. ACK chỉ được gửi sau khi xử lý thành công. Nếu worker chết trước ACK, RabbitMQ đưa message từ Unacked về Ready rồi giao cho worker khác với cờ redelivery; vì vậy hệ thống có ngữ nghĩa **at-least-once**. Trong hệ thống thật, thao tác ghi kết quả nên idempotent theo `SubmissionId` để tránh xử lý trùng. NACK có thể dùng `requeue=true` cho lỗi tạm thời hoặc `requeue=false` cho dữ liệu hỏng không thể phục hồi.

## 4. Kết quả chạy đúng

### CD1 – MessageSender và TaskProcessor

- Khi worker tắt, ba công việc tạo `Ready=3, Unacked=0`.
- Bật `TaskProcessor`: nhận đủ ba task, in ACK cho từng task.
- Kết thúc: `Ready=0, Unacked=0, Total=0`.
- Ảnh đồng thời hiển thị PowerShell thật, MSSV, commit code và tab Queues của RabbitMQ Management.

![CD1 – MessageSender và TaskProcessor](anh/CD1.png)

### CD2 – Submission.Api và Grading.Worker

- POST hợp lệ trả `HTTP 202`, `submissionId=1001`, trạng thái `Processing`.
- `Grading.Worker` nhận đúng submission.
- Queue kết thúc `Ready=0, Unacked=0, Total=0`.
- Ảnh đồng thời hiển thị terminal API/worker và trang quản trị RabbitMQ thật.

![CD2 – Submission API và Grading Worker](anh/CD2.png)

## 5. Bảng phá thử

| Mã ca | Thao tác | Dự đoán trước | Kết quả thực tế | Giải thích | Ảnh minh chứng |
|---|---|---|---|---|---|
| **PT1** | Gửi POST có `assignmentId`, `studentId` nhưng thiếu `answerText`; worker đang chạy với manual ACK. | API vẫn trả `202`; worker phát hiện dữ liệu thiếu và không ACK/NACK; queue có `Ready=0, Unacked=1`. | **Đúng dự đoán:** HTTP 202, worker in `LOI PT1 ... GIU Unacked=1`, Management API ghi `Ready=0, Unacked=1, Total=1`. | API chịu trách nhiệm tiếp nhận bất đồng bộ; lỗi nội dung được quan sát ở worker. Giữ message Unacked giúp nhìn rõ failure trước khi quyết định retry/dead-letter. | ![PT1](anh/PT1.png) |
| **PT2** | Giữ API chạy, thực hiện `docker stop edusubmit-rabbitmq`, sau đó POST bài hợp lệ. | API trả `500`; terminal ghi `RabbitMQ.Client.Exceptions.BrokerUnreachableException`. | **Đúng dự đoán:** HTTP 500; log có `BrokerUnreachableException`, `Connection refused 127.0.0.1:5672`. | Không có broker nên publisher không thể xác nhận message đã vào queue; API không được trả 202 giả. | ![PT2](anh/PT2.png) |
| **PT3** | Worker W1 nhận bài với delay 30 giây; dừng cưỡng bức đúng PID trước ACK, sau đó bật W2. | Trước kill: `Ready=0, Unacked=1`; sau kill: `Ready=1, Unacked=0`; W2 nhận lại cùng submission và in `GIAO LAI`. | **Đúng dự đoán:** W1 giữ submission 1001 ở Unacked; sau kill message trở về Ready; W2 nhận lại ID 1001, chấm và queue về 0. | Kết nối của W1 đóng trước ACK nên RabbitMQ tự requeue; cờ redelivery cho biết đây là lần giao lại. | ![PT3a – trước kill](anh/PT3a.png)<br>![PT3b – sau kill](anh/PT3b.png) |
| **PT4** | Tắt `Grading.Worker`, nộp liên tiếp ba bài, quan sát queue rồi bật worker lại. | Khi worker tắt: `Ready=3`; sau khi bật: worker chấm đủ ba bài và `Ready=0`. | **Đúng dự đoán:** ba POST đều 202, queue `Ready=3, Unacked=0`; W1 chấm IDs 1001–1003, kết thúc `Ready=0, Unacked=0`. | Queue tách tốc độ tiếp nhận của API khỏi tốc độ xử lý; công việc tồn lại an toàn và được xử lý khi consumer quay lại. | ![PT4a – worker tắt](anh/PT4a.png)<br>![PT4b – worker bật lại](anh/PT4b.png) |

Sau mỗi ca, broker/queue được khôi phục trước khi chuyển sang ca kế tiếp. Container, API và worker chỉ thuộc phạm vi Bài 6.

## 6. Kiểm tra ảnh minh chứng

Tất cả ảnh là ảnh chụp cửa sổ thật, không dùng ảnh sinh bởi AI. Mỗi ảnh đều thấy:

- thao tác hoặc lệnh đã chạy;
- kết quả thực tế;
- đường dẫn chứa `dtc245200016`;
- commit code thật `47c3b7bf`.

| Ảnh | Dung lượng | Nội dung chính |
|---|---:|---|
| `CD1.png` | 220.31 KB | Sender, worker, ACK và RabbitMQ Queues 0/0. |
| `CD2.png` | 197.46 KB | HTTP 202, Grading.Worker và RabbitMQ Queues 0/0. |
| `PT1.png` | 48.74 KB | Thiếu answerText, HTTP 202, Unacked 1. |
| `PT2.png` | 259.02 KB | Docker stop, HTTP 500, BrokerUnreachableException. |
| `PT3a.png` | 49.95 KB | Trước kill: Ready 0, Unacked 1. |
| `PT3b.png` | 49.59 KB | Sau kill: Ready 1 và GIAO LAI. |
| `PT4a.png` | 47.92 KB | Worker tắt, ba POST 202, Ready 3. |
| `PT4b.png` | 55.29 KB | Worker bật lại, chấm đủ ba bài, Ready 0. |

Không ảnh nào vượt 1.000.000 byte; toàn bộ liên kết ảnh trong README dùng đường dẫn tương đối.

## 7. Tự đối chiếu quy định nộp lại

| Tiêu chí | Minh chứng |
|---|---|
| Chạy được – tối đa 4 điểm | Đúng 4 project; hai solution build 0 warning/0 error; CD1 và CD2 có terminal + RabbitMQ Management thật. |
| Phá thử có ảnh – tối đa 2 điểm | Đủ PT1, PT2, PT3a/b, PT4a/b và đã nhúng trực tiếp vào bảng. |
| Giải thích – tối đa 2 điểm | Ba câu về HTTP 202, luồng năm bước và ACK/NACK/prefetch/redelivery. |
| `requests.http` – tối đa 1 điểm | 16 ca có `# Mong đợi`, kết quả chạy thật 16/16 PASS. |
| Git và PR – tối đa 1 điểm | Nhánh nộp lại riêng, từ 8 commit trong lịch sử, diff chỉ thuộc thư mục cá nhân/Bai6; PR do sinh viên tạo sau khi push. |

Đây là tự đối chiếu minh chứng, không phải khẳng định điểm chính thức của giảng viên.
