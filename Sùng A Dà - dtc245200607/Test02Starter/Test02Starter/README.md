# Bài kiểm tra số 2 — Mã đề 08

Ứng dụng cấp vật tư gồm client gRPC, dịch vụ gRPC và RabbitMQ worker. Máy cần .NET 10 SDK và RabbitMQ đang chạy trên `localhost` (AMQP port `5672`).

## Build

NuGet dùng thư mục `offline-feed` đi kèm. Nếu máy đã cài .NET 10 SDK, tại thư mục solution chạy:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

## Chạy

Mở ba terminal tại thư mục solution và chạy lần lượt:

```powershell
dotnet run --project Worker
```

```powershell
dotnet run --project Server
```

```powershell
dotnet run --project Client -- http://localhost:5000
```

Client yêu cầu mã mặt hàng và số lượng. Server khai báo queue `workshop.materials` và gửi JSON qua default exchange (`""`) với routing key `workshop.materials`. Server chỉ trả mã phiếu sau khi gửi thành công. Worker in phiếu rồi ack; JSON sai cú pháp bị nack với `requeue=false`.
