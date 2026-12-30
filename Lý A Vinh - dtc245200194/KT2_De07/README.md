# Bài kiểm tra số 2 — Mã đề 07: Điều chuyển sách

Solution .NET 10 gồm đủ 4 project để nộp:
1. `Library.Contracts`: protobuf dùng chung và kiểu dữ liệu JSON.
2. `Library.GrpcServer`: gRPC server, kiểm tra request, tạo mã phiếu và gửi RabbitMQ.
3. `Library.Client`: console client, gọi unary RPC và đặt deadline 3 giây.
4. `Library.Worker`: consumer độc lập, giải mã JSON, ghi console, ACK/NACK thủ công.

## 1. Yêu cầu môi trường
- .NET 10 SDK.
- RabbitMQ đã khởi động tại `localhost:5672`.
- Tài khoản mặc định trong project: `guest` / `guest`.

Nếu cần khởi động RabbitMQ bằng Docker:
```powershell
docker run -d --name library-rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

## 2. Restore và build
Mở PowerShell tại thư mục chứa `LibraryTransfer.slnx`:
```powershell
dotnet restore .\LibraryTransfer.slnx
dotnet build .\LibraryTransfer.slnx
dotnet dev-certs https --trust
```

## 3. Chạy theo thứ tự
Mở 3 cửa sổ PowerShell tại thư mục solution.

Cửa sổ 1 — chạy Worker trước (Worker tự khai báo queue):
```powershell
dotnet run --project .\Library.Worker
```

Cửa sổ 2 — chạy gRPC Server:
```powershell
dotnet run --project .\Library.GrpcServer
```

Cửa sổ 3 — chạy Client:
```powershell
dotnet run --project .\Library.Client -- BOOK001 5
```

Kết quả dự kiến:
- Client in mã phiếu điều chuyển.
- Worker in mã phiếu, mã đầu sách và số bản sách.

## 4. Kiểm tra validation
```powershell
dotnet run --project .\Library.Client -- "" 5
dotnet run --project .\Library.Client -- "   " 5
dotnet run --project .\Library.Client -- BOOK001 0
dotnet run --project .\Library.Client -- BOOK001 -2
```
Các request không hợp lệ phải nhận `InvalidArgument`; server không publish message cho các request này.

## 5. Đối chiếu yêu cầu đề
| Mục | Vị trí triển khai |
|---|---|
| 1 | `Library.Contracts/Protos/library.proto` |
| 2 | `Library.GrpcServer.csproj`, `Services/LibraryGrpcService.cs`, `Program.cs` |
| 3 | `Library.Client/Program.cs` |
| 4 | `LibraryGrpcService.TransferBooks()` — kiểm tra `IsNullOrWhiteSpace` và `Quantity < 1` |
| 5 | `TransferMessage.cs` và `LibraryGrpcService.cs` — cùng `transferId` trong JSON/reply |
| 6 | `LibraryGrpcService.cs` — `QueueDeclareAsync`, default exchange `""`, routing key `library.transfers`, await publish |
| 7 | `Library.Worker/Worker.cs` — worker tự kết nối và khai báo queue |
| 8 | `Worker.cs` — deserialize JSON và `Console.WriteLine` |
| 9 | `Library.Client/Program.cs` — deadline 3 giây và phân biệt exception |
| 10 | `Worker.cs` — `autoAck: false`, ACK sau ghi, JSON lỗi NACK `requeue: false` |

## 6. Ghi chú cấu hình
- gRPC server chạy HTTPS tại `https://localhost:5001` theo `Properties/launchSettings.json`.
- RabbitMQ được cấu hình tại `localhost` với `guest/guest` trong cả server và worker.
- Nếu môi trường của bạn dùng thông tin RabbitMQ khác, sửa `ConnectionFactory` trong `LibraryGrpcService.cs` và `Worker.cs`.
- `BasicPublishAsync` được await trước khi trả reply. Đây là yêu cầu publish hoàn tất ở phía client RabbitMQ; nếu đề yêu cầu publisher confirms từ broker thì cần bật publisher confirms riêng.
