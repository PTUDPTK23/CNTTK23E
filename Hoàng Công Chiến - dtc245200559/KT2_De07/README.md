# Bài kiểm tra số 2: Điều chuyển sách

Solution gồm ba project .NET 10:

- `Client`: nhận mã đầu sách và số lượng từ command line, gọi RPC unary `TransferBooks` và in JSON phiếu nhận được.
- `Server`: kiểm tra dữ liệu, tạo mã phiếu, publish JSON vào RabbitMQ queue `library.transfers`, rồi trả JSON trong reply gRPC.
- `Worker`: consume queue với manual ack; ack sau khi in phiếu hợp lệ, reject JSON sai với `requeue=false`.

## Chạy

Khởi chạy RabbitMQ bằng Docker Compose:

```powershell
docker compose up -d rabbitmq
```

RabbitMQ dùng user `library`, mật khẩu `library-dev`; cổng AMQP là `5672`, giao diện quản trị là `http://localhost:15672`. Trong thư mục chứa solution, mở ba terminal:

```powershell
dotnet run --project Worker
dotnet run --project Server
dotnet run --project Client -- BOOK-001 3
```

Server lắng nghe gRPC HTTP/2 tại `http://localhost:5000`. Có thể đặt `GRPC_PORT` để đổi cổng; client dùng `GRPC_SERVER_URL` để đổi địa chỉ. Server và worker dùng `RABBITMQ_HOST`, `RABBITMQ_USER`, `RABBITMQ_PASSWORD` (mặc định lần lượt là `localhost`, `library`, `library-dev`).

Để build:

```powershell
dotnet build Test02Starter.slnx
```
