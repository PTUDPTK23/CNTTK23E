# Bài kiểm tra số 2 — Mã đề 08

Solution dùng .NET 10 và nguồn NuGet offline trong `offline-feed`.

## Build

Từ thư mục chứa solution:

```powershell
dotnet build Test02Starter.slnx
```

## Chạy

Đảm bảo RabbitMQ đã chạy trên `localhost`, sau đó mở các terminal riêng tại thư mục chứa solution:

1. Worker (có thể chạy trước server):

   ```powershell
   dotnet run --project Worker\Worker.csproj
   ```

2. gRPC server:

   ```powershell
   dotnet run --project Server\Server.csproj
   ```

3. Client, truyền mã mặt hàng và số lượng:

   ```powershell
   dotnet run --project Client\Client.csproj -- VT-001 5
   ```

Client in mã phiếu nhận từ server. Worker in cùng mã phiếu, mã mặt hàng và số lượng cho mỗi message.
Nếu chạy client không có đủ hai tham số, chương trình sẽ hỏi hai giá trị trong console.
