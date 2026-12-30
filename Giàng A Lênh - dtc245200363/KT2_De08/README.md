# Bài kiểm tra số 2 – Mã đề 08: Cấp vật tư cho xưởng

Solution gồm 4 project:

- `Materials.Contracts`: hợp đồng gRPC dùng chung và tệp `materials.proto`.
- `Materials.Server`: dịch vụ gRPC, kiểm tra dữ liệu, sinh mã phiếu và publish JSON vào RabbitMQ.
- `Materials.Client`: console client nhận mã mặt hàng/số lượng từ tham số dòng lệnh; deadline 3 giây.
- `Materials.Worker`: consumer độc lập; manual ack, JSON lỗi bị reject với `requeue=false`.

## Yêu cầu môi trường

- .NET SDK 10.0 (project đặt `net10.0`).
- RabbitMQ đang chạy tại `localhost:5672`, tài khoản mặc định `guest` / `guest`.
- NuGet truy cập được hoặc các package đã có trong cache.

Các package chính: `Google.Protobuf 3.31.1`, `Grpc.Core.Api 2.71.0`,
`Grpc.Tools 2.71.0`, `Grpc.AspNetCore 2.71.0`, `Grpc.Net.Client 2.71.0`,
`RabbitMQ.Client 6.8.1`.

## Build

Mở PowerShell tại thư mục chứa `Materials.sln`:

```powershell
dotnet restore .\Materials.sln
dotnet build .\Materials.sln
```

Nếu muốn đặt cache NuGet ở ổ E:

```powershell
$env:NUGET_PACKAGES = "E:\NuGet\packages"
dotnet restore .\Materials.sln
dotnet build .\Materials.sln
```

## Chạy chương trình

Mở 3 cửa sổ PowerShell riêng, đều tại thư mục solution.

**Cửa sổ 1 – Worker** (có thể chạy trước server):

```powershell
dotnet run --project .\Materials.Worker
```

**Cửa sổ 2 – gRPC Server**:

```powershell
dotnet run --project .\Materials.Server
```

Server lắng nghe HTTP/2 tại `http://localhost:5000`.

**Cửa sổ 3 – Client**:

```powershell
dotnet run --project .\Materials.Client -- VT001 20
```

Kết quả client mẫu:

```text
Đã gửi phiếu thành công. Mã phiếu: PX-...
```

Worker sẽ in một dòng tương ứng:

```text
Đã xử lý phiếu: PX-... | Mặt hàng: VT001 | Số lượng: 20
```

## Kiểm tra yêu cầu

Dữ liệu hợp lệ:

```powershell
dotnet run --project .\Materials.Client -- VT001 20
```

Mã mặt hàng trống:

```powershell
dotnet run --project .\Materials.Client -- "   " 20
```

Số lượng không hợp lệ:

```powershell
dotnet run --project .\Materials.Client -- VT001 0
```

Hai trường hợp không hợp lệ trả `InvalidArgument` và không publish message.

## Ghi chú kỹ thuật

- Queue `workshop.materials` được khai báo durable ở cả publisher và worker.
  Do đó worker có thể khởi động trước dịch vụ gRPC.
- Publisher gửi qua default exchange (`exchange: ""`) với routing key
  `workshop.materials`; message được đánh dấu persistent.
- Worker dùng `autoAck: false`, ack sau khi ghi console thành công.
- JSON sai cú pháp hoặc dữ liệu không hợp lệ bị `BasicNack(requeue: false)`.
- RabbitMQ.Client 6.8.1 được chọn để dùng API đồng bộ `CreateConnection`,
  `CreateModel`, `BasicPublish`, `BasicAck` ổn định và ngắn gọn.

## Lưu ý khi chạy

Nếu RabbitMQ không dùng cổng/tài khoản mặc định, sửa `HostName`, `Port`,
`UserName`, `Password` trong `Materials.Server/Services/MaterialsGrpcService.cs`
và `Materials.Worker/Program.cs` cho trùng cấu hình broker.
