# Bài kiểm tra số 2 — Mã đề 08: Cấp vật tư cho xưởng

## Thông tin sinh viên

- **Họ và tên:** Thùng Tuấn Bằng
- **MSSV:** DTC245200302
- **Mã đề:** De08
- **Thư mục nộp bài:** `Thùng Tuấn Bằng - DTC245200302/KT2_De08`

## Cấu trúc giải pháp (.NET 10)

- `Test02Starter.slnx` — solution chính gồm 3 project
- `Protos/materials.proto` — hợp đồng gRPC dùng chung (`IssueMaterials`)
- `Client/` — ứng dụng console gọi `IssueMaterials` (deadline 3 giây, phân biệt `DeadlineExceeded` và `InvalidArgument`)
- `Server/` — dịch vụ gRPC (`Grpc.AspNetCore` + `RabbitMQ.Client` 7.1.2, xác thực dữ liệu, sinh mã phiếu, gửi JSON qua default exchange vào `workshop.materials` với publisher confirms)
- `Worker/` — worker độc lập (`BackgroundService` + `RabbitMQ.Client` 7.1.2, tự khai báo `workshop.materials`, tắt `autoAck`, ack sau khi ghi xong, reject `requeue=false` khi JSON sai cú pháp)
- `NuGet.Config` & `offline-feed/` — nguồn gói NuGet offline đi kèm đề

## Yêu cầu môi trường

- .NET 10 SDK
- RabbitMQ đang chạy trên `localhost:5672`

## Hướng dẫn biên dịch và chạy

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

### 1. Chạy Worker trước (Terminal 1)

```powershell
dotnet run --project Worker --no-build
```

### 2. Chạy Server gRPC (Terminal 2)

```powershell
dotnet run --project Server --no-build
```

Server lắng nghe HTTP/2 tại `http://localhost:5000`.

### 3. Gọi từ Client (Terminal 3)

```powershell
# Yêu cầu hợp lệ
dotnet run --project Client --no-build -- THEP-01 25

# Kiểm tra lỗi InvalidArgument
dotnet run --project Client --no-build -- "   " 10
dotnet run --project Client --no-build -- THEP-01 0
```
