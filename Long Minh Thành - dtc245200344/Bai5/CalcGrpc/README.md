# Bài 5: CalcGrpc (gRPC với .NET 10)

## Cấu trúc dự án

- `src/CalcGrpcService/Protos/calculator.proto`: hợp đồng Protobuf (`Calculator` với 4 unary RPC: `Add`, `Subtract`, `Multiply`, `Divide` và 1 server-streaming RPC: `MultiplicationTable`).
- `src/CalcGrpcService/`: máy chủ gRPC (`CalculatorService`, cấu hình Kestrel HTTP/2 trong `appsettings.json`).
- `src/CalcGrpcClient/`: máy khách gRPC gọi các RPC unary, kiểm thử xử lý lỗi (`InvalidArgument`), `DeadlineExceeded`, `Cancelled`, và đọc server streaming.

## Cách chạy (2 terminal)

Mở 2 terminal tại thư mục `CalcGrpc`:

- **Terminal 1 (máy chủ):**
  ```powershell
  dotnet run --project src/CalcGrpcService --urls http://localhost:5200
  ```
- **Terminal 2 (máy khách):**
  ```powershell
  dotnet run --project src/CalcGrpcClient -- http://localhost:5200
  ```

> **Minh chứng chạy được:** *(Chụp ảnh 2 cửa sổ terminal máy chủ & máy khách sau khi chạy và dán vào đây)*

## Bảng phá thử CalcGrpc (4 cột)

| Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Mở `http://localhost:5200` bằng trình duyệt | Trình duyệt gửi HTTP/1.1 nên máy chủ từ chối với lỗi 400 | `400 "HTTP/1.x request ... HTTP/2 only endpoint"` | Máy chủ chỉ nói HTTP/2 |
| Xóa khối `"Kestrel"` trong `appsettings.json` | Máy chủ chạy `http://` mặc định nhận HTTP/1.1 nên gRPC client bị lỗi kết nối giao thức | `Internal ... HTTP_1_1_REQUIRED` | Không TLS phải ép `Http2` |
| Tắt máy chủ rồi chạy máy khách | Máy khách không kết nối được tới `localhost:5200` và báo `Unavailable` | `Unavailable "Error connecting to subchannel."` | Máy chủ không bắt máy |
| `.proto` máy khách đổi số: `a = 2; b = 1` | Thứ tự trường bị đảo nên phép trừ và phép chia bị đảo ngược toán hạng `a` và `b` | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0.04` | Trên dây chỉ có số thứ tự (field tag), không gửi tên trường |
| `.proto` máy khách đổi tên: `so_thu_nhat = 1` | Chỉ đổi tên trường nhưng giữ nguyên tag `= 1` nên kết quả vẫn đúng | `Subtract(10, 3) = 7` (đúng) | Tên trường không đi trên dây |
| `MultiplicationTable` với `Number = 10` | Máy chủ từ chối vì `Number` ngoài khoảng `1..9` và trả mã lỗi `InvalidArgument` | `InvalidArgument "So phai tu 1 den 9."` | Máy chủ kiểm tra dữ liệu đầu vào |
| Đổi `rpc Add` thành `Cong` ở máy chủ | Biên dịch thất bại do `CalculatorService` đang `override Add` không còn tồn tại | Lỗi build `CS0115: 'CalculatorService.Add(...)': no suitable method found to override` | Lệch hợp đồng lộ ra ngay lúc biên dịch |
