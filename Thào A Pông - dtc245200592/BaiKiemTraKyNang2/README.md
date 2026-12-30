# BÀI KIỂM TRA KỸ NĂNG SỐ 2 – MÃ ĐỀ 08
## HỆ THỐNG CẤP VẬT TƯ CHO XƯỞNG

## 1. Giới thiệu

Xây dựng hệ thống cấp phát vật tư sử dụng C#, .NET, gRPC và RabbitMQ.

Khi Client gửi yêu cầu cấp vật tư, gRPC Server kiểm tra dữ liệu, tạo mã phiếu cấp vật tư và gửi thông tin dưới dạng JSON vào RabbitMQ. Worker độc lập nhận thông điệp, xử lý và hiển thị thông tin phiếu.

## 2. Cấu trúc Solution

Solution gồm 4 project:

- Materials.Contracts: Chứa file .proto dùng chung giữa Client và Server.
- Materials.GrpcServer: Cung cấp gRPC Service, kiểm tra dữ liệu, tạo mã phiếu và gửi thông điệp đến RabbitMQ.
- Materials.Client: Ứng dụng Console nhập mã vật tư, số lượng và gọi gRPC Server.
- Materials.Worker: Ứng dụng độc lập nhận thông điệp từ RabbitMQ và xử lý phiếu cấp vật tư.

## 3. Công nghệ sử dụng

- C# và .NET 10.
- gRPC và Protocol Buffers.
- RabbitMQ.Client 7.3.1.
- RabbitMQ chạy bằng Docker.
- JSON để trao đổi dữ liệu giữa Server và Worker.

## 4. Cấu hình RabbitMQ

RabbitMQ sử dụng:

- Host: localhost
- Port: 5672
- Username: printuser
- Password: printpass123
- Queue: workshop.materials

Kiểm tra container:

```powershell
docker ps

