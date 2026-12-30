# Bài kiểm tra số 2 - Điều chuyển sách

Solution giữ nguyên ba project `Client`, `Server` và `Worker`. Hợp đồng gRPC dùng chung nằm tại `Protos/transfer.proto`; Client và Server sinh mã từ cùng tệp này. NuGet được cấu hình dùng thư mục `offline-feed`.

## Yêu cầu môi trường

- .NET 10 SDK
- RabbitMQ đang chạy tại `localhost:5672` (tài khoản mặc định `guest`/`guest`)

## Restore và build

Chạy tại thư mục chứa `Test02Starter.slnx`:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

## Chạy chương trình

Mở ba terminal tại thư mục chứa solution. Khởi động RabbitMQ trước, sau đó chạy Worker, Server, rồi Client:

```powershell
dotnet run --project .\Worker\Worker.csproj
```

```powershell
dotnet run --project .\Server\Server.csproj
```

```powershell
dotnet run --project .\Client\Client.csproj -- BOOK001 5
```

Client đặt deadline 3 giây. Server chỉ trả mã phiếu sau khi gửi JSON vào queue `library.transfers` qua default exchange thành công. Worker ACK sau khi ghi thông tin phiếu; JSON sai cú pháp bị NACK với `requeue=false`.

Thử dữ liệu không hợp lệ bằng các lệnh:

```powershell
dotnet run --project .\Client\Client.csproj -- "   " 5
dotnet run --project .\Client\Client.csproj -- BOOK001 0
dotnet run --project .\Client\Client.csproj -- BOOK001 -1
```
