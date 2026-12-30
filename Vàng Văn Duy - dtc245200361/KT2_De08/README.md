# KT2 — De08

Yêu cầu: .NET 10 SDK và RabbitMQ chạy trên `localhost`.
NuGet restore dùng nguồn nuget.org.

## Restore và build

Từ thư mục chứa `Test02Starter.slnx`:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Client/Client.csproj --no-restore
dotnet build Server/Server.csproj --no-restore
dotnet build Worker/Worker.csproj --no-restore
```

Có thể build toàn bộ bằng `dotnet build Test02Starter.slnx --no-restore`.

## Chạy

Mở ba terminal tại thư mục solution. Chạy worker, server, rồi client:

```powershell
dotnet run --project Worker/Worker.csproj
dotnet run --project Server/Server.csproj
dotnet run --project Client/Client.csproj -- VT-001 5
```

Client cũng có thể chạy không kèm tham số để nhập mã mặt hàng và số lượng.
