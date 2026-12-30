# Bài kiểm tra số 2 — Đề 07: Điều chuyển sách

**Họ và tên:** Hoàng Tiến Anh  
**Mã sinh viên:** DTC235200025  
**Mã đề:** 07 — Điều chuyển sách

Bài làm thực hiện mục 1–9. Worker dùng autoAck: true; chưa làm mục 10.

## Chuẩn bị và build

Cần .NET 10 SDK, RabbitMQ tại localhost:5672 (guest/guest).
Server dùng HTTP/2 tại http://localhost:5000.
Mở terminal trong thư mục chứa Test02Starter.slnx:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Bản nộp lấy các gói phụ thuộc từ nuget.org khi chạy dotnet restore; cần Internet cho lần khôi phục đầu tiên. Không nộp thư mục cache, bin/, obj/ hoặc .vs/.

## Chạy bài

Khởi động RabbitMQ. Mở ba terminal tại thư mục solution.

Terminal 1 — Worker có thể chạy trước Server:

```powershell
dotnet run --project Worker --no-build
```

Terminal 2:

```powershell
dotnet run --project Server --no-build
```

Terminal 3:

```powershell
dotnet run --project Client --no-build -- BOOK001 5
```

Client in mã phiếu mới. Worker in một dòng gồm cùng mã phiếu, BOOK001 và số bản 5.
Nhấn Ctrl+C để dừng chương trình.

## Kiểm tra lỗi

```powershell
dotnet run --project Client --no-build -- BOOK001 0
dotnet run --project Client --no-build -- BOOK001 -1
dotnet run --project Client --no-build -- "   " 2
dotnet run --project Client --no-build -- "" 2
```

Server trả InvalidArgument trước khi kết nối hoặc gửi RabbitMQ. Client in thông báo dữ liệu không hợp lệ.
Mỗi lời gọi có deadline 3 giây; khi nhận DeadlineExceeded, Client in thông báo hết thời hạn riêng.
Các lỗi gRPC khác được in kèm mã trạng thái. Hết deadline không khẳng định phiếu chưa được gửi, vì vậy Client không tự động gửi lại.

## Đối chiếu yêu cầu

| Mục | Mã nguồn |
| --- | --- |
| 1 | Protos/library.proto: unary TransferBooks, request book_id/quantity, reply transfer_id |
| 2 | Server.csproj sinh lớp cơ sở; BookTransferService kế thừa; Program.cs AddGrpc/MapGrpcService |
| 3 | Client.csproj sinh client stub; Client/Program.cs đọc tham số, gọi RPC, in mã phiếu |
| 4 | BookTransferService kiểm tra mã đầu sách trống/khoảng trắng và số bản dưới 1 |
| 5 | Server sinh GUID; JSON có TransferId, BookId, Quantity; reply trả cùng TransferId |
| 6 | Server khai báo library.transfers và await publish qua default exchange, routing key library.transfers |
| 7 | Worker chạy độc lập, tự khai báo hàng đợi và đăng ký consumer |
| 8 | Worker giải mã JSON, in một dòng có mã phiếu, mã đầu sách, số bản |
| 9 | Client đặt deadline 3 giây, phân biệt DeadlineExceeded và InvalidArgument |

Server và Worker khai báo cùng cấu hình queue: durable, không exclusive, không auto-delete.

