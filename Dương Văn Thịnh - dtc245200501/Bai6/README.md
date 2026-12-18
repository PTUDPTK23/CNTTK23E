# Bài 6 — RabbitMQ và Worker Service

Dự án .NET 8 minh họa gửi công việc qua RabbitMQ, xử lý bất đồng bộ bằng worker và theo dõi kết quả chấm bài.

## Các project

- `MessageSender`: publish task lên RabbitMQ.
- `TaskProcessor`: tiêu thụ task với manual ack và prefetch 1.
- `Submission.Api`: nhận bài, publish job và trả trạng thái/điểm.
- `Grading.Worker`: tiêu thụ bài, chấm và publish kết quả.
- `EduSubmit.Contracts`: thư viện message dùng chung cho API và worker.

## Chạy hệ thống nộp bài

Cần .NET 8 SDK và Docker Desktop. Mở PowerShell tại thư mục `Bai6`:

```powershell
docker compose up -d
dotnet restore
dotnet run --project src/Submission.Api --urls http://localhost:5000
```

Mở terminal khác để chạy worker:

```powershell
dotnet run --project src/Grading.Worker
```

Có thể chạy thêm worker thứ hai để quan sát phân phối công việc:

```powershell
$env:WORKER_NAME="W2"
dotnet run --project src/Grading.Worker
```

RabbitMQ Management ở `http://localhost:15672` (guest/guest). API mặc định kết nối `localhost`; đổi host và thông tin đăng nhập bằng `RabbitMq__HostName`, `RabbitMq__UserName`, `RabbitMq__Password`. `WORKER_NAME` đặt tên worker và `GRADING_DELAY_SECONDS` đặt thời gian chấm (0–120 giây).

Chạy riêng hai project minh họa queue tổng quát bằng các terminal khác:

```powershell
dotnet run --project src/TaskProcessor
dotnet run --project src/MessageSender -- "hello from MessageSender"
```

## Giải thích

1. **Vì sao queue và message đều bền?** Queue khai báo `durable` và publisher đặt message `Persistent`, giúp RabbitMQ có thể khôi phục queue và message sau khi broker khởi động lại. Hai cài đặt này bổ sung cho nhau.
2. **Vì sao dùng manual ack và prefetch 1?** Worker chỉ ack sau khi publish kết quả thành công. Nếu worker dừng trước ack, RabbitMQ giao lại message. `prefetch=1` giới hạn mỗi worker một bài chưa xử lý, tránh nhận quá nhiều việc rồi giữ chúng ở trạng thái unacked.
3. **Priority hoạt động thế nào?** Queue bài khai báo `x-max-priority=3`; message có priority 1–3. Khi có nhiều bài đang chờ, RabbitMQ ưu tiên bài có mức cao hơn. Priority không ngắt bài worker đang chấm và không đổi thứ tự các bài đã được giao.

## Bảng chạy đúng và phá thử

Mỗi ảnh cần chụp màn hình thật, đọc được, có thao tác và kết quả, đường dẫn chứa `dtc245200501`, cùng mã commit ngắn (`git rev-parse --short HEAD`); PNG/JPG tối đa 1 MB. Chụp cửa sổ bằng Win+Shift+S. Không dùng ảnh minh họa hoặc ảnh của người khác.

| Mã | Thao tác và kết quả cần thấy | Ảnh |
|---|---|---|
| CD1 | API đang chạy; POST hợp lệ trả 202 và trả URL theo dõi. | ![CD1](anh/CD1.png) |
| CD2 | Worker chấm xong; RabbitMQ Management hiển thị queue và các cột Ready/Unacked. | ![CD2](anh/CD2.png) |
| PT1 | POST thiếu `answerText` vẫn 202; worker ghi lỗi; queue có Unacked = 1. | ![PT1](anh/PT1.png) |
| PT2 | Tắt RabbitMQ rồi POST; API trả 500 có `BrokerUnreachableException`. | ![PT2](anh/PT2.png) |
| PT3a | Tắt worker giữa lúc chấm; queue hiển thị bài được giao lại về Ready. | ![PT3a](anh/PT3a.png) |
| PT3b | Bật worker khác; bài được nhận lại và log có `GIAO LAI`. | ![PT3b](anh/PT3b.png) |
| PT4a | Tắt worker, gửi 3 bài; queue Ready = 3. | ![PT4a](anh/PT4a.png) |
| PT4b | Bật worker; Ready giảm về 0 sau khi cả 3 bài được chấm. | ![PT4b](anh/PT4b.png) |

Ảnh phải khớp với mô tả trong từng hàng. PT1 cố ý để message thiếu dữ liệu chưa ack để quan sát Unacked; sau khi chụp, dừng worker để RabbitMQ trả message vào queue, rồi xóa message thử trong Management trước khi tiếp tục các ca khác.

## Giới hạn

Trạng thái và điểm hiện được lưu trong RAM của API nên mất khi API khởi động lại. Công thức điểm chỉ để minh họa: 5 điểm cộng 1 điểm mỗi 100 ký tự, tối đa 10 điểm. API không có xác thực.
