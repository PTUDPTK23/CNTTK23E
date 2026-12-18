# Bài 6 – RabbitMQ và Worker Service

**Trịnh Ngọc Tường – dtc245200211 – CNTTK23E**

Bản nộp lại theo [README repository lớp](https://github.com/PTUDPTK23/CNTTK23E#readme), quy định cập nhật ngày 17/12/2026.
PR gốc [#294](https://github.com/PTUDPTK23/CNTTK23E/pull/294) đã merge và đóng ngày 17/12/2026. PR mới bổ sung quy định minh chứng, không mở lại PR đã merge.

## 1. Mã nguồn và môi trường

| Thư mục | Vai trò |
|---|---|
| TaskQueueDemo/src/MessageSender | Gửi công việc mẫu |
| TaskQueueDemo/src/TaskProcessor | Worker Service xử lý công việc và ACK |
| AsyncQueueSubmissionSystem/src/Submission.Api | Nhận bài và gửi GradingJobMessage |
| AsyncQueueSubmissionSystem/src/Grading.Worker | Chấm bài rồi ACK |
| Messaging.Contracts, EduSubmit.Contracts | Thư viện hợp đồng dữ liệu |
| Notification.Worker | Bài tập mở rộng về competing consumers |
| anh | Minh chứng CD1, CD2, PT1, PT2, PT3a/b, PT4a/b |
| evidence/resubmit | Lệnh, phản hồi HTTP và log gốc của lần chạy mới |

Yêu cầu .NET SDK 10, Docker Desktop và RabbitMQ Management. Hai solution build được, đủ bốn project chương trình bắt buộc, ngoài các thư viện hợp đồng và Notification.Worker.
`.gitignore` loại trừ bin/, obj/, .vs/ và tệp cá nhân của IDE.

## 2. Chạy bài

Máy thực hành đã có broker của ứng dụng khác ở 5672/15672 và API khác ở 5000.
Để được phép tắt broker trong PT2 mà không ảnh hưởng ứng dụng đó, lần nộp lại dùng container riêng, chỉ bind localhost.

```powershell
docker run -d --name bai6-resubmit-rabbitmq -p 127.0.0.1:5679:5672 -p 127.0.0.1:15679:15672 rabbitmq:3-management
```

Trang Queues thực tế là http://localhost:15679/#/queues, tài khoản guest/guest.
Đây là cổng quản trị 15672 bên trong container được ánh xạ thành 15679 trên máy. Queue vẫn là edusubmit.grading.jobs.

### TaskQueueDemo

Từ Bai6/TaskQueueDemo, chạy trong hai Terminal riêng. Demo này dùng broker mặc định localhost:5672.

```powershell
dotnet build TaskQueueDemo.slnx
dotnet run --project src/MessageSender -- 5
```

```powershell
dotnet run --project src/TaskProcessor
```

![TaskQueueDemo gửi và nhận năm công việc, ảnh lần thực hành trước](images/01-taskqueue-gui-nhan.png)

### EduSubmit

Từ Bai6/AsyncQueueSubmissionSystem, mở Terminal riêng cho API và Worker.
Các biến môi trường chỉ có hiệu lực trong cửa sổ hiện tại, vì vậy cần đặt RabbitMq__Port ở cả hai cửa sổ.

```powershell
$env:RabbitMq__Port="5679"
dotnet run --project src/Submission.Api --no-launch-profile -- --urls http://localhost:5001
```

```powershell
$env:RabbitMq__Port="5679"
$env:WORKER_NAME="W1"
dotnet run --project src/Grading.Worker
```

Mở [requests.http](AsyncQueueSubmissionSystem/requests.http), dùng REST Client chọn Send Request.
File có 9 ca, mỗi ca có dòng `# Mong đợi: ...`. Thay mã bài trong GET trạng thái bằng submissionId nhận từ POST.
Các ca gồm GET /, POST đúng, GET trạng thái, 404, thiếu answerText, JSON hỏng, Priority 3, Priority 9 và broker tắt.

## 3. Ba câu giải thích

### Vì sao API trả 202?

API đã tiếp nhận bài và gửi công việc vào RabbitMQ. Việc chấm diễn ra ở Worker sau đó, nên chưa thể trả điểm tại thời điểm nhận bài.
HTTP 202 cùng statusUrl giúp client biết bài đã được nhận và có địa chỉ hỏi lại.
Phiên bản một chiều này chưa có cơ chế Worker cập nhật SubmissionStore nên GET vẫn là Processing sau khi Worker in điểm.
Store nằm trong bộ nhớ và mất khi API khởi động lại.

```mermaid
flowchart LR
    A["1. Client POST"] --> B["2. API kiểm tra, cấp mã Processing"]
    B --> C["3. Publish vào RabbitMQ"]
    C --> D["4. API trả 202 + statusUrl"]
    C --> E["5. Worker chấm rồi ACK"]
```

Sau publish, phản hồi HTTP và việc Worker xử lý diễn ra độc lập.

### Ready và Unacked khác nhau thế nào?

Ready là công việc còn chờ giao. Unacked là công việc đã giao nhưng consumer chưa xác nhận hoàn thành.
Worker dùng autoAck false, prefetch 1 và chỉ ACK sau khi chấm xong.
Khi kết nối đóng trước ACK, broker đưa công việc về Ready để giao lại.
Ảnh PT3a/b cho thấy quá trình này. Có thể xử lý trùng nếu tác vụ hoàn tất nhưng ACK chưa đến broker, ứng dụng thật cần chống trùng bằng SubmissionId.

### Vì sao Notification nghe chung queue không nhận tất cả bài?

Các consumer cùng queue cạnh tranh để lấy việc. RabbitMQ chia các thông điệp cho consumer đang sẵn sàng.
Bài được Notification ACK sẽ không được Grading chấm trong lần giao bình thường.
Muốn hai dịch vụ có bản sao, dùng fanout exchange với hai queue riêng. Nếu thông báo cần điểm, Grading phát SubmissionGraded sau khi chấm và Notification nghe queue sự kiện đó.

```mermaid
flowchart LR
    API[Submission.Api] --> EX[Fanout exchange]
    EX --> GQ[grading.queue]
    EX --> NQ[notification.queue]
    GQ --> G[Grading.Worker]
    NQ --> N[Notification.Worker]
```

Fanout là đề xuất cho BT4, chưa triển khai exchange mới trong bản này.

## 4. Chạy đúng – CD1 và CD2

Ảnh CD1, CD2 và các ảnh PT chụp giao diện trình duyệt của bộ chạy thử đang hoạt động, chứa lệnh thật, stdout API/Worker và phản hồi HTTP.
Đường dẫn có MSSV và kết quả git rev-parse --short HEAD xuất hiện ở đầu ảnh. Bên phải là trang Queues thật nhúng trực tiếp từ RabbitMQ.
Ảnh chụp tự động từ trình duyệt, không ghép hoặc vẽ chữ vào ảnh. Hậu tố -web là bản sao để đối chiếu.
**Giới hạn minh chứng** – đã thử chụp Windows Terminal trực tiếp nhưng API chụp màn hình trả ảnh đen/thanh tiêu đề. Không đưa ảnh lỗi vào bản nộp.
Ảnh hiện tại chưa đáp ứng nguyên dạng ảnh Win+Shift+S của cửa sổ terminal trong hướng dẫn lớp. Người chấm có thể yêu cầu chụp lại đúng dạng.

![CD1 – API trả 202, Worker chấm rồi ACK, queue về 0](anh/CD1.png)

![CD2 – Worker tắt, API vẫn nhận bài và Ready tăng](anh/CD2.png)

![CD2 – trang Queues thật cùng lệnh và kết quả](anh/CD2-web.png)

## 5. Bảng phá thử có ảnh

Ảnh PT1 tái hiện lỗi bản giáo trình bằng chế độ Lab riêng. Mặc định đã sửa bằng kiểm tra đầu vào và trả 400.
Không đổi kết quả 400 thành 202 trong báo cáo của chế độ mặc định.

| Ca và thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích | Ảnh |
|---|---|---|---|---|
| PT1 – Bật Lab ở API và Worker, POST thiếu answerText | API 202, Worker lỗi, Unacked 1 | 202; Worker ghi NullReferenceException, giữ thông điệp chưa ACK; Unacked 1 | Tái hiện bản chưa kiểm tra đầu vào. Khi tắt Lab, API trả 400 | ![PT1](anh/PT1.png) ![Queues PT1](anh/PT1-web.png) |
| PT2 – Dừng broker riêng rồi POST | 500 BrokerUnreachableException | API 500, log có BrokerUnreachableException | Không kết nối được broker để publish | ![PT2](anh/PT2.png) |
| PT3 – Tắt W1 giữa lúc chấm, bật W2 | Unacked 1 chuyển về Ready 1, W2 nhận GIAO LAI | W1 chưa ACK, broker trả việc, W2 chấm và ACK | Kết nối đóng trước xác nhận | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| PT4 – Tắt Worker, nộp ba bài, bật lại | Ready 3 rồi về 0 | Ba POST 202, Ready 3; Worker chấm đủ ba bài, Ready/Unacked về 0 | Công việc chờ trong RabbitMQ khi Worker chưa chạy | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) ![Queues PT4](anh/PT4a-web.png) |

### Tái hiện PT1 và quay về chế độ an toàn

Trong cả hai cửa sổ API và Worker, đặt biến sau trước khi chạy. Chỉ dùng cho bài thử thiếu answerText.

```powershell
$env:Lab__LegacyMissingAnswer="true"
```

API bỏ qua kiểm tra StudentId/AnswerText trong Lab. Worker tái hiện lỗi AnswerText null và giữ chưa ACK để quan sát.
Sau khi chụp ảnh, dừng Worker Lab. Bộ chạy tự động xóa đúng thông điệp thử hỏng trên broker riêng để không kẹt các ca sau.
Tắt Lab và khởi động lại API/Worker để dùng bản có kiểm tra đầu vào.

```powershell
Remove-Item Env:Lab__LegacyMissingAnswer -ErrorAction SilentlyContinue
```

PT2 chỉ dừng container bai6-resubmit-rabbitmq, không dừng autograder-rabbitmq.
PT3 đặt GRADING_DELAY_SECONDS=120 ở W1 trong lần kiểm tra riêng để đủ thời gian quan sát trước ACK.
PT4 không có consumer khác cùng queue trong lúc gửi ba bài.

## 6. Bài tập mở rộng đã thực hiện

BT1 có Priority mặc định 1 trong request và message. API chỉ nhận 1–3, sai trả 400; Worker in Priority.
Priority là dữ liệu của bài tập, chưa bật cơ chế sắp xếp ưu tiên của broker.

| BT2 – Worker | Mã bài đã chấm trong lần chạy trước | Tổng |
|---|---|---|
| W1 | 1001, 1004, 1007, 1010 | 4 |
| W2 | 1002, 1005, 1008 | 3 |
| W3 | 1003, 1006, 1009 | 3 |

Tổng 10 bài, không mã trùng trong log hoàn tất. Tỷ lệ có thể thay đổi theo thời điểm nhận và ACK.
BT4 lần chạy trước có Grading nhận 1012, 1014, 1016, 1018 và Notification nhận 1013, 1015, 1017, 1019.
Log cũ nằm trong evidence/BT2-*.log và evidence/BT4-*.log. Ảnh kết xuất log cũ trong images chỉ là tài liệu bổ sung, không dùng thay ảnh phá thử mới.

## 7. Kiểm chứng và tái tạo ảnh

Build hai solution đã thành công, 0 lỗi. Bản nộp lại được build trong worktree riêng tránh DLL bị khóa bởi ứng dụng người dùng.

```powershell
dotnet build Bai6/AsyncQueueSubmissionSystem -p:BaseOutputPath=bin/Resubmit/
```

scripts/resubmit-evidence.py chạy API cổng 5017, giao diện xem trực tiếp cổng 5018 và broker riêng 5679/15679.
Script dùng Playwright và Microsoft Edge có sẵn, chạy tuần tự CD1, CD2, PT1–PT4, sau đó kiểm tra HTTP mặc định.

```powershell
python -m pip install -r Bai6/scripts/requirements-evidence.txt
python Bai6/scripts/resubmit-evidence.py
```

scripts/resubmit-pt3.py chạy lại riêng PT3 với thời gian chấm 120 giây. Chỉ chạy khi script trước đã kết thúc, không có consumer nào khác trên queue của broker riêng.
Script chụp giao diện trình duyệt bằng Playwright. Không khẳng định ảnh tự động thay thế hoàn toàn ảnh cửa sổ terminal trong thông báo.
Mã commit trong ảnh xác định bản mã nguồn đã chạy trước khi thêm các ảnh vào commit tiếp theo.
Log từng ca nằm tại evidence/resubmit/*.txt và stdout tiến trình tại evidence/resubmit/*.log.
Mỗi PNG mới dưới 1 MB. Các tiến trình API/Worker do script tạo được dừng khi kết thúc.

## 8. Đối chiếu quy định nộp lại

| Tiêu chí | Điểm | Minh chứng |
|---|---|---|
| Chạy được | 4 | CD1, CD2, đủ bốn project bắt buộc |
| Phá thử có ảnh | 2 | Bốn ca PT1–PT4, ảnh nhúng trong bảng |
| Giải thích | 2 | Ba câu ở mục 3, kèm sơ đồ |
| requests.http | 1 | Chín ca, mỗi ca có dòng Mong đợi |
| Git và PR | 1 | Hơn tám commit, PR mới đúng tên, chỉ sửa Bai6 của sinh viên, không bin/obj/.vs |

README lớp hiện ghi hạn 23:00 ngày 17/12/2026 và bài sau ngày 17/12/2026 tính 0 điểm, khác giờ 21:00 trong ảnh thông báo được cung cấp.
Lần bổ sung này thực hiện ngày 18/12/2026, không sửa ngày hoặc cam kết điểm chấm.
