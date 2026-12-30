# Bài kiểm tra thường xuyên số 2

**Sinh viên:** Mã Dương Quốc  
**Mã sinh viên:** DTC245200935  
**Đề:** Đề 07

## 1. Nội dung bài

Xây dựng hệ thống gồm ba project:

- **Client**: gửi yêu cầu phát hành phiếu vật tư bằng gRPC.
- **Server**: nhận gRPC, kiểm tra dữ liệu và đưa phiếu vào RabbitMQ.
- **Worker**: tiêu thụ phiếu từ RabbitMQ, kiểm tra JSON và ghi kết quả xử lý.

## 2. Công nghệ sử dụng

- .NET 10
- gRPC và Google Protocol Buffers
- ASP.NET Core
- RabbitMQ.Client 7.1.2
- RabbitMQ chạy tại `localhost:5672`

## 3. Cấu trúc solution

- `Protos/issue.proto`: hợp đồng gRPC và các message
- `Client/`: chương trình máy khách
- `Server/`: máy chủ gRPC và RabbitMQ publisher
- `Worker/`: RabbitMQ consumer
- `offline-feed/`: các gói NuGet phục vụ khôi phục offline

## 4. Khôi phục và chạy chương trình

Mở terminal tại thư mục chứa `Test02Starter.slnx`:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Đảm bảo RabbitMQ đang chạy tại `localhost:5672`, sau đó mở ba terminal:

```powershell
dotnet run --project Server\Server.csproj
```

```powershell
dotnet run --project Worker\Worker.csproj
```

```powershell
dotnet run --project Client\Client.csproj
```

Server chạy tại `http://localhost:5000`. Worker chờ queue `issue`. Tại Client, nhập lần lượt:

1. Mã máy
2. Số lượng
3. Tiêu đề
4. Mô tả

Phiếu hợp lệ sẽ nhận trạng thái `SUBMITTED`, được đưa vào queue `issue` và được Worker xử lý.

## 5. Luồng xử lý

```text
Client -> gRPC -> Server -> RabbitMQ queue "issue" -> Worker
```

## 6. RabbitMQ Management

RabbitMQ Management có thể truy cập tại:

```text
http://localhost:15672
```

Tài khoản mặc định trong môi trường local:

```text
guest / guest
```
