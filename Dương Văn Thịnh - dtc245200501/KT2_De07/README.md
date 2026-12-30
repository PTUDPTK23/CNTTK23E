# Bài kiểm tra số 2 — Mã đề 07

**Sinh viên:** Dương Văn Thịnh  
**Mã sinh viên:** dtc245200501

Giải pháp gồm `Client`, dịch vụ gRPC `Server`, worker `Worker` và hợp đồng dùng chung tại `Contracts/library_transfer.proto`. RabbitMQ mặc định kết nối `localhost` với thông tin đăng nhập mặc định.

Máy cần có .NET 10 SDK và RabbitMQ trên localhost. Từ thư mục chứa solution, chạy:

    dotnet restore Test02Starter.slnx
    dotnet build Test02Starter.slnx --no-restore

Khởi động worker và dịch vụ trong hai terminal riêng:

    dotnet run --project Worker
    dotnet run --project Server

Gọi từ terminal thứ ba:

    dotnet run --project Client -- BOOK-001 3

Client đặt deadline 3 giây; server từ chối mã đầu sách trống hoặc số bản nhỏ hơn 1 trước khi gửi. Phiếu được gửi qua default exchange vào `library.transfers`; worker in phiếu sau đó ack, và từ chối JSON lỗi với `requeue=false`.

NuGet sử dụng thư mục `offline-feed` đi kèm.
