# Bài kiểm tra số 2

Giải nén toàn bộ gói rồi mở Test02Starter.slnx. Viết bài trong ba project Client, Server và Worker theo mã đề được giao. Tự chọn vị trí, tạo hợp đồng .proto và cấu hình sinh mã cho máy khách và máy chủ.

Máy cần có .NET 10 SDK và RabbitMQ trên localhost. Trong thư mục chứa solution, chạy:

    dotnet restore Test02Starter.slnx
    dotnet build Test02Starter.slnx --no-restore

NuGet sử dụng thư mục offline-feed đi kèm. Nộp mã nguồn cả solution theo đề.

Các lệnh trên chạy từ thư mục chứa `Test02Starter.slnx` (nếu terminal đang ở
`D:\Test02Starter`, hãy chạy `cd .\Test02Starter` trước). Để chạy thử, mở ba
terminal tại thư mục này và chạy lần lượt:

    dotnet run --project Worker
    dotnet run --project Server
    dotnet run --project Client -- BOOK001 3

Trước khi build lại trên Windows, dừng Server và Worker đang chạy bằng Ctrl+C
để các file `.exe` trong thư mục `bin` không bị khóa.
