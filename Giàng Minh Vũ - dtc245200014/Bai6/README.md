# Bài 6 — RabbitMQ và xử lý nền

README này là hướng dẫn nộp và chạy chung cho hai solution trong thư mục. Nội dung theo yêu cầu chấm của cô; hai README trong từng solution vẫn được giữ để ghi hướng dẫn riêng.

## Project được tính

Bài có **4 project ứng dụng** theo yêu cầu chấm và giữ nguyên 2 project thư viện hợp đồng dùng chung:

| Nhóm | Project | Vai trò |
|---|---|---|
| Ứng dụng 1 | `TaskQueueDemo/src/MessageSender` | Tạo `TaskMessage`, serialize JSON và gửi vào `demo.task.queue`. |
| Ứng dụng 2 | `TaskQueueDemo/src/TaskProcessor` | Worker nền nhận, xử lý, rồi ACK hoặc NACK message. |
| Ứng dụng 3 | `AsyncQueueSubmissionSystem/src/Submission.Api` | Nhận bài qua HTTP, kiểm tra dữ liệu và publish grading job. |
| Ứng dụng 4 | `AsyncQueueSubmissionSystem/src/Grading.Worker` | Worker nền chấm giả lập và ACK sau khi xử lý. |
| Hợp đồng dùng chung, giữ lại | `TaskQueueDemo/src/Messaging.Contracts` | Chứa `TaskMessage` và tên queue của demo. |
| Hợp đồng dùng chung, giữ lại | `AsyncQueueSubmissionSystem/src/EduSubmit.Contracts` | Chứa request, response, grading job và tên queue EduSubmit. |

Hai solution riêng, không nhân đôi: `TaskQueueDemo/TaskQueueDemo.slnx` và `AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx`. Mỗi solution có ba project; tổng cộng sáu `.csproj`, trong đó bốn project ứng dụng ở trên là số được tính theo thông báo của cô.

## Ba nội dung giải thích

1. **Vì sao API trả 202:** `202 Accepted` xác nhận API đã kiểm tra yêu cầu và xếp job thành công vào RabbitMQ; worker chưa chắc đã chấm xong. Vì vậy API không chờ điểm để trả `200`.
2. **Luồng và ACK:** client gửi HTTP POST → `Submission.Api` tạo submission và publish `GradingJobMessage` vào queue bền vững `edusubmit.grading.jobs` → `Grading.Worker` nhận, chấm giả lập và chỉ ACK sau khi hoàn tất. Demo `TaskQueueDemo` cũng dùng producer, JSON message, queue `demo.task.queue` và consumer.
3. **Ready, Unacked và bảo đảm giao:** `Ready` là message đang đợi worker; `Unacked` là message đã giao nhưng chưa ACK/NACK. Nhiều consumer trên cùng queue là competing consumers: mỗi message được giao cho một consumer. Nếu worker mất kết nối trước ACK, RabbitMQ có thể giao lại message; đó là at-least-once và có thể xử lý lặp, không phải exactly-once.

## Cấu hình và chuẩn bị

- .NET SDK mục tiêu: .NET 10.
- RabbitMQ AMQP: `localhost:5673`; trang quản trị: `http://localhost:15673`.
- Submission API: `http://localhost:5000`.
- Cấu hình hai ứng dụng dùng `localhost:5673` trong `appsettings.json`; có thể override bằng biến môi trường .NET. Không đổi sang cổng 5672.
- Không đưa thông tin đăng nhập thật vào tệp cấu hình/PR. Với broker cục bộ dùng tài khoản đã được cấu hình trên máy.

Trước khi chạy, mở Docker Desktop nếu dùng broker bằng Docker. Chỉ khởi động container `edusubmit-rabbitmq` nếu container đúng tên đã tồn tại và đang dừng; không dừng/xóa container khác, không xóa volume. Nếu container không tồn tại hoặc cổng bị chiếm, dừng và xác minh cấu hình broker thay vì tự thay đổi dịch vụ khác.

```powershell
docker ps -a --filter "name=^/edusubmit-rabbitmq$"
Test-NetConnection localhost -Port 5673
Test-NetConnection localhost -Port 15673
```

Nếu container riêng đã tồn tại nhưng dừng:

```powershell
docker start edusubmit-rabbitmq
docker ps --filter "name=^/edusubmit-rabbitmq$"
```

## Build hai solution

Mở PowerShell tại thư mục `Bai6`:

```powershell
Set-Location "D:\Code_demo\Bai1\CNTTK23E\Giàng Minh Vũ - dtc245200014\Bai6"
dotnet build .\TaskQueueDemo\TaskQueueDemo.slnx
dotnet build .\AsyncQueueSubmissionSystem\AsyncQueueSubmissionSystem.slnx
```

## Chạy tuần tự

### Demo `TaskQueueDemo`

1. Xác nhận broker theo phần chuẩn bị ở trên.
2. Cửa sổ PowerShell thứ nhất, từ `Bai6`:

   ```powershell
   dotnet run --project .\TaskQueueDemo\src\MessageSender
   ```

   Mặc định producer gửi năm message `TASK-0001` đến `TASK-0005` vào `demo.task.queue` rồi thoát.
3. Cửa sổ PowerShell thứ hai:

   ```powershell
   dotnet run --project .\TaskQueueDemo\src\TaskProcessor -- --Worker:Name=W1
   ```

   Worker log từng message và ACK sau khi xử lý. Dừng bằng `Ctrl+C`.
4. Thử retry có chủ ý bằng producer với tên task `TEMP-FAIL-ONCE-demo` hoặc `TEMP-FAIL-ALWAYS-demo`; xem `TaskQueueDemo/README.md` để biết giới hạn retry. Không gửi payload thử vào queue khác.

### `AsyncQueueSubmissionSystem`

1. Cửa sổ RabbitMQ: xác nhận đúng broker/cổng `5673`.
2. Cửa sổ API, từ `Bai6`:

   ```powershell
   dotnet run --project .\AsyncQueueSubmissionSystem\src\Submission.Api
   ```

   API lắng nghe `http://localhost:5000`.
3. Cửa sổ worker:

   ```powershell
   dotnet run --project .\AsyncQueueSubmissionSystem\src\Grading.Worker
   ```

   Worker mặc định là `W1`, chờ hai giây trước khi chấm. Có thể chạy worker thứ hai ở cửa sổ riêng với `$env:WORKER_NAME = "W2"`. Dừng worker bằng `Ctrl+C`; delivery chưa ACK sẽ được broker giao lại khi kết nối đóng.
4. Dùng REST Client mở `AsyncQueueSubmissionSystem/requests.http` để chạy health, submit, status, validation và BT1/BT2. Mỗi request có dòng `# Mong đợi` riêng.

Kết quả mong đợi: API health trả `200`; POST hợp lệ trả `202` cùng `submissionId`, `statusUrl`, `status=Processing`; GET ID hợp lệ trả `200`; ID lạ trả `404`; JSON lỗi, thiếu/whitespace `answerText`, hoặc priority ngoài 1–3 trả `400`. Khi publish thất bại vì broker không khả dụng, API trả `500`, không trả `202` giả. Priority chỉ được ghi log/điều chỉnh delay theo code hiện có; queue không được cấu hình RabbitMQ priority.

Worker in điểm giả lập (`>=80` ký tự: 10; `>=40`: 8; `>=12`: 6; ngắn hơn: 3). Luồng Bài 6 là một chiều; worker không cập nhật API, nên status vẫn `Processing` sau khi chấm.

## Bảng phá thử

Các kết quả trong bảng được đối chiếu trực tiếp với ảnh hiện có; đường dẫn tương đối nằm trong thư mục anh/.

| Ca | Thao tác | Dự đoán theo yêu cầu | Kết quả quan sát | Giải thích / giới hạn an toàn | Ảnh |
|---|---|---|---|---|---|
| CD1 | Chạy producer và một worker của TaskQueueDemo. | Producer gửi năm task; worker xử lý và ACK. | Ảnh cho thấy producer gửi TASK-0001 đến TASK-0005 và W1 xử lý/ACK cả năm. Queue sau cùng không hiển thị trong ảnh. | Ảnh thể hiện thao tác và kết quả tại thư mục bài; commit ngắn 38fe42b8. | [CD1](anh/CD1.png) (104.5 KB; có đường dẫn và commit) |
| CD2 | API POST hợp lệ, worker và RabbitMQ. | API trả 202; worker chấm; RabbitMQ thể hiện Ready/Unacked. | CD2a cho thấy POST 202 và worker Da cham; CD2b cho thấy đúng queue với Ready=0, Unacked=0. | Hai ảnh ghép thành một ca; status cơ bản không được worker cập nhật và vẫn Processing. | [CD2a](anh/CD2a.png) (109.2 KB; có đường dẫn và commit), [CD2b](anh/CD2b.png) (97.4 KB; thiếu đường dẫn/commit) |
| PT1 | Bật PT1_DEMO_MODE=true trong Development, POST thiếu answerText. | API 202; worker báo lỗi và giữ delivery Unacked=1. | Ảnh cho thấy cờ PT1, HTTP 202, log PT1 TEST FAILURE, Unacked=1. Chế độ demo có kiểm soát, mặc định tắt. | Chỉ dùng queue sạch; giải phóng delivery theo hướng dẫn Async README. | [PT1](anh/PT1.png) (249.9 KB; thiếu commit hiển thị) |
| PT2a | Tắt RabbitMQ rồi POST bài hợp lệ. | API trả HTTP 500 do broker không khả dụng. | Khung terminal bên trái trong ảnh PT2 ghi HTTP 500. | Bằng chứng cho nhánh lỗi phía API. | [PT2a — khung trái](anh/PT2.png) |
| PT2b | Kiểm tra RabbitMQ sau khi tắt broker. | Container RabbitMQ ở trạng thái Exited. | Khung terminal bên phải trong cùng ảnh PT2 cho thấy container `edusubmit-rabbitmq` đã dừng. | Hai nhánh PT2a/PT2b được chụp cùng một cửa sổ; ảnh đầy đủ được giữ nguyên. | [PT2b — khung phải](anh/PT2.png) |
| PT3a | W1 nhận job rồi dừng trong lúc chấm, trước ACK. | Unacked=1. | Ảnh cho thấy queue Unacked=1 và log W1 dừng khi đang chấm, delivery chưa ACK. | Đây là trạng thái trước giao lại. | [PT3a](anh/PT3a.png) (346.7 KB; thiếu commit hiển thị) |
| PT3b | W2 nhận lại delivery sau khi W1 dừng. | Log GIAO LAI; xử lý/ACK xong queue Ready=0, Unacked=0. | Ảnh cho thấy log W2 GIAO LAI, Da cham và queue 0/0. | Minh chứng at-least-once; xử lý lặp có thể xảy ra. | [PT3b](anh/PT3b.png) (240.2 KB; thiếu commit hiển thị) |
| PT4a | Dừng worker, gửi ba bài hợp lệ. | Ready=3, Unacked=0. | Ảnh RabbitMQ hiển thị Ready=3, Unacked=0, Total=3. | Ảnh cùng cửa sổ lệnh gửi ba request. | [PT4a](anh/PT4a.png) (215.0 KB; thiếu commit hiển thị) |
| PT4b | Bật worker, đợi xử lý ba bài. | Ba job được chấm; Ready=0, Unacked=0. | Ảnh log đủ submission 6–8 đã chấm; RabbitMQ về 0/0. | Khớp với ba job đã xếp ở PT4a. | [PT4b](anh/PT4b.png) (244.7 KB; thiếu commit hiển thị) |
**Đối chiếu PT1:** Ảnh PT1 chứng minh riêng chế độ PT1_DEMO_MODE trong Development: API nhận bài thiếu answerText với 202, worker ghi PT1 TEST FAILURE và giữ delivery Unacked=1. Khi chế độ này tắt, validation thường trả 400. Không chạy lại PT1 trong lượt này.

## RabbitMQ và xử lý lỗi

- Ready là số message chờ worker; Unacked là số message đã giao nhưng chưa được ACK/NACK.
- Nhiều consumer trên cùng queue là competing consumers; mỗi message được giao cho một consumer. Worker dừng trước ACK khiến RabbitMQ giao lại sau khi connection đóng.
- Bảo đảm là at-least-once; xử lý có thể lặp. Không tuyên bố exactly-once.
- Trong lượt xác minh này, queue edusubmit.grading.jobs sau hai POST hợp lệ có Ready=0, Unacked=0, một consumer.

## .gitignore và Git local

Cả hai .gitignore có quy tắc bỏ qua bin/, obj/ và .vs/. Các thư mục build không nằm trong danh sách file nộp. Nhánh nộp có 10 commit; PR để người nộp tự tạo.

## Trạng thái kiểm chứng ngày 17/12/2026

- Build trực tiếp hai solution trong workspace: TaskQueueDemo thành công, 0 warning/0 error; AsyncQueueSubmissionSystem thành công, 0 warning/0 error.
- requests.http có 22 request, tất cả có dòng # Mong đợi. Đã chạy 8 kiểm tra HTTP với dữ liệu thử: GET / 200; POST hợp lệ 202; GET status ID vừa tạo 200; ID lạ 404; thiếu answerText 400; JSON sai 400; Priority 3 là 202; Priority 9 là 400. Không khẳng định đã chạy cả 22 request hoặc chạy chúng trong REST Client.
- Hai POST hợp lệ tạo submission 9 và 10; worker xử lý xong, queue trở về Ready=0 và Unacked=0.
- Ảnh hiện có được giữ nguyên. CD1, CD2a/CD2b, PT1, PT2a/PT2b, PT3a/PT3b, PT4a/PT4b đã được nhúng tại hàng tương ứng. PT2a và PT2b cùng trỏ tới ảnh toàn cửa sổ `anh/PT2.png`, lần lượt đối chiếu hai khung terminal.
- Chưa có ảnh mới chụp trong lượt này cho build 0 lỗi và kết quả sáu ca requests.http. Bằng chứng Priority 3/9 vừa được chạy hiện có trong kết quả lượt làm việc nhưng chưa có ảnh chụp màn hình đạt tiêu chí của cô. Không biến kết quả văn bản thành ảnh giả.
- Nhánh nộp riêng đã được push để tạo PR thủ công; PR chưa được tạo.

## Tài liệu chi tiết

- [TaskQueueDemo](TaskQueueDemo/README.md)
- [AsyncQueueSubmissionSystem](AsyncQueueSubmissionSystem/README.md)
