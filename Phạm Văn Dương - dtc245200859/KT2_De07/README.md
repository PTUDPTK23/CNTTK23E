# Bài kiểm tra số 2 · Đề 07 · Điều chuyển sách

**Phạm Văn Dương · DTC245200859**

Cần .NET 10 SDK và RabbitMQ đang chạy trên `localhost:5672` với tài khoản mặc định `guest/guest`. Solution dùng các gói NuGet trong thư mục `offline-feed`.

Chạy tại thư mục chứa solution.

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Mở ba cửa sổ terminal tại thư mục này. Có thể chạy worker trước dịch vụ gRPC.

| Cửa sổ | Lệnh |
| --- | --- |
| Worker | `dotnet run --project Worker --no-build` |
| Dịch vụ gRPC | `dotnet run --project Server --no-build` |
| Máy khách | `dotnet run --project Client --no-build -- ISBN-001 3` |

Máy khách hiển thị mã phiếu nhận được. Worker ghi mã phiếu tương ứng cùng mã đầu sách và số bản sách.

Để kiểm tra lỗi dữ liệu, chạy `dotnet run --project Client --no-build -- ISBN-001 0`.
