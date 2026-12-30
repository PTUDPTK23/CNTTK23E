# Điều chuyển sách

Solution dùng .NET 8, gRPC và RabbitMQ.Client **6.8.1**. Hợp đồng gRPC chung nằm tại `Protos/transfer.proto`; server và client sinh mã từ cùng tệp này. Server và worker khai báo cùng hàng đợi durable `library.transfers` trên RabbitMQ localhost.

## Tạo project và cài package

Các project đã được tạo trong starter. Để dựng lại từ đầu bằng các tên tương ứng:

```powershell
dotnet new sln -n Test02Starter
dotnet new console -n Client -f net8.0
dotnet new web -n Server -f net8.0
dotnet new console -n Worker -f net8.0
dotnet sln add Client/Client.csproj Server/Server.csproj Worker/Worker.csproj
```

Thêm package (phiên bản RabbitMQ.Client cố định 6.8.1, dùng API đồng bộ `CreateModel`/`BasicPublish`):

```powershell
dotnet add Client package Google.Protobuf --version 3.28.2
dotnet add Client package Grpc.Net.Client --version 2.66.0
dotnet add Client package Grpc.Tools --version 2.66.0
dotnet add Server package Grpc.AspNetCore --version 2.64.0
dotnet add Server package Grpc.Tools --version 2.66.0
dotnet add Server package RabbitMQ.Client --version 6.8.1
dotnet add Worker package RabbitMQ.Client --version 6.8.1
```

Sau đó thêm các mục `<Protobuf Include="..\Protos\transfer.proto" GrpcServices="Client" />` vào Client và `GrpcServices="Server"` vào Server như trong csproj hiện có. `NuGet.Config` sử dụng nguồn nuget.org để restore các package.

## Build và chạy

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Server chờ RabbitMQ publisher confirm trước khi trả mã phiếu, nên lỗi publish sẽ không bị báo thành công cho Client. Worker là console app thuần và không cần ASP.NET Core runtime.

Thứ tự chạy trong các cửa sổ terminal riêng:

1. Khởi động RabbitMQ trên localhost.
2. `dotnet run --project Worker` (queue sẽ được tạo nếu chưa tồn tại).
3. `dotnet run --project Server` (gRPC HTTP/2 tại `http://localhost:5000`).
4. `dotnet run --project Client -- BOOK-001 4`

Client in mã phiếu; Worker in mã phiếu, mã đầu sách và số bản. Client đặt deadline 3 giây. Server kiểm tra dữ liệu trước khi kết nối/publish RabbitMQ.

## Kiểm thử lỗi

- **InvalidArgument:** `dotnet run --project Client -- "   " 2` hoặc `dotnet run --project Client -- BOOK-001 0`.
- **DeadlineExceeded:** dừng server, sau đó chạy server với độ trễ mô phỏng lớn hơn 3 giây. PowerShell:

  ```powershell
  $env:TRANSFER_DELAY_MS = '5000'
  dotnet run --project Server
  ```

  Ở terminal Client, gọi lại bằng `dotnet run --project Client -- BOOK-001 2`. Server mặc định không trì hoãn; xóa biến bằng `$env:TRANSFER_DELAY_MS = $null` sau bài thử.
- **JSON sai cú pháp:** giữ Worker consumer bình thường đang chạy, mở terminal khác và chạy `dotnet run --project Worker -- --publish-invalid`. Worker sẽ in thông báo loại bỏ và gửi `BasicNack(requeue:false)`, rồi tiếp tục nghe queue.

## Mã nguồn

- `Protos/transfer.proto`: RPC unary và request/reply.
- `Server/LibraryTransferService.cs`, `Server/TransferTicket.cs`, `Server/Program.cs`: kiểm tra đầu vào, JSON, publish và endpoint gRPC.
- `Client/Program.cs`: gọi stub, deadline và thông báo lỗi.
- `Worker/Program.cs`: consumer manual-ack, parse/validate, log và nack JSON lỗi.
