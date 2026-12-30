# Bài kiểm tra số 2

Giải nén toàn bộ gói rồi mở Test02Starter.slnx. Viết bài trong ba project Client, Server và Worker theo mã đề được giao. Tự chọn vị trí, tạo hợp đồng .proto và cấu hình sinh mã cho máy khách và máy chủ.

Máy cần có .NET 10 SDK và RabbitMQ trên localhost. Trong thư mục chứa solution, chạy:

    dotnet restore Test02Starter.slnx
    dotnet build Test02Starter.slnx --no-restore

Lần đầu restore cần kết nối NuGet.org để tải các gói thư viện.

## Đề 08 – Cấp vật tư cho xưởng

Sau khi build, mở ba terminal tại thư mục chứa Test02Starter.slnx. RabbitMQ mặc định dùng localhost:5672. Nếu dùng cổng 5688, chạy `$env:RABBITMQ_PORT = "5688"` ở cả terminal Worker và Server trước khi chạy ứng dụng.

1. Worker đăng ký nhận phiếu từ hàng đợi `workshop.materials`.

       dotnet run --project Worker --no-build

2. Server nhận yêu cầu gRPC qua HTTP/2 tại `http://localhost:5088`.

       dotnet run --project Server --no-build

3. Client gửi mã mặt hàng và số lượng.

       dotnet run --project Client --no-build -- VT01 5
       dotnet run --project Client --no-build -- VT01 0
       dotnet run --project Client --no-build -- "   " 2

Lệnh đầu trả mã phiếu trùng với mã in ở Worker. Hai lệnh sau trả InvalidArgument trước khi gửi vào hàng đợi. Client chờ tối đa 3 giây.

Để thử JSON lỗi, vào RabbitMQ Management, chọn Queues → workshop.materials → Publish message, gửi nội dung `{bad`. Worker từ chối phiếu sai, không đưa lại vào hàng đợi. Chạy lại lệnh hợp lệ để kiểm tra Worker vẫn nhận phiếu và ACK sau khi in.

