# Bài kiểm tra số 2

Mã đề 08 — Cấp vật tư cho xưởng. Solution gồm máy khách gRPC, dịch vụ gRPC, worker RabbitMQ và hợp đồng dùng chung trong `Contracts/materials.proto`.

Máy cần có .NET 10 SDK và RabbitMQ đang chạy trên `localhost`. Trong thư mục chứa solution, khôi phục và build:

    dotnet restore Test02Starter.slnx
    dotnet build Test02Starter.slnx --no-restore

NuGet sử dụng thư mục `offline-feed` đi kèm.

Chạy worker trước (có thể chạy worker trước dịch vụ), sau đó chạy dịch vụ và máy khách:

    dotnet run --project Worker/Worker.csproj
    dotnet run --project Server/Server.csproj --urls http://localhost:5000
    dotnet run --project Client/Client.csproj -- MAT-001 5

Máy khách có thể dùng địa chỉ dịch vụ khác bằng biến môi trường `GRPC_ADDRESS`. Lời gọi có deadline 3 giây; worker chỉ ack sau khi ghi phiếu ra console và từ chối JSON sai với `requeue=false`.
