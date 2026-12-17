# Bài 5: Xây dựng dịch vụ và máy khách gRPC với .NET 10 (`CalcGrpc`)

- **Sinh viên thực hiện:** Vàng Thị Sinh
- **Mã sinh viên:** dtc241200007
- **Học phần:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục

```text
Bai5/
├── CalcGrpc/
│   ├── src/
│   │   ├── CalcGrpcService/      # Máy chủ gRPC (HTTP/2, cổng 5200)
│   │   │   ├── Protos/
│   │   │   │   └── calculator.proto
│   │   │   ├── Services/
│   │   │   │   └── CalculatorService.cs
│   │   │   ├── Program.cs
│   │   │   └── appsettings.json
│   │   └── CalcGrpcClient/       # Máy khách gRPC (Unary, RpcException, Deadline, Cancellation, Server Streaming)
│   │       └── Program.cs
│   └── CalcGrpc.slnx
├── anh/
│         # Ảnh chụp minh chứng hai tiến trình chạy thật
└── README.md
```

---

## 2. Hướng dẫn chạy chương trình

Mở hai cửa sổ Terminal tại thư mục `Bai5/CalcGrpc`:

**Terminal 1 – Chạy máy chủ (`CalcGrpcService`):**
```powershell
dotnet run --project src/CalcGrpcService --urls http://localhost:5200
```

**Terminal 2 – Chạy máy khách (`CalcGrpcClient`):**
```powershell
dotnet run --project src/CalcGrpcClient -- http://localhost:5200
```

---

## 3. Minh chứng chạy được

Máy chủ `CalcGrpcService` lắng nghe trên `http://localhost:5200` (HTTP/2), và máy khách `CalcGrpcClient` chạy các trường hợp:

- **Unary:** `Add(10, 20) = 30`, `Multiply(7, 8) = 56`, `Divide(100, 4) = 25`
- **Lỗi `RpcException`:** `Divide(10, 0)` trả về `InvalidArgument` với thông điệp `"Khong the chia cho 0."`
- **Deadline & Hủy (`CancellationToken`):** bắt `DeadlineExceeded` khi quá hạn và `Cancelled` khi hủy
- **Server streaming (`MultiplicationTable`):** máy chủ ghi dần 10 dòng bảng nhân theo thời gian (`DelayMs = 200`), máy khách đọc bằng `ResponseStream.ReadAllAsync()`; trường hợp bảng 9 có deadline `700 ms` nhận được các dòng trước hạn rồi dừng với `DeadlineExceeded`

![Minh chứng chạy được 1](../anh/chayduoc01.png)

![Minh chứng chạy được 2](../anh/chayduoc02.png)

![Minh chứng kết quả chạy bước 6](../anh/buoc6.png)
![Minh chứng kết quả chạy bước 7](../anh/buoc7.png)
![Minh chứng kết quả chạy bước 8](../anh/buoc8.png)



---

## 4. Phá thử `CalcGrpc`

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Mở `http://localhost:5200` bằng trình duyệt | Trình duyệt không đọc được gRPC và báo lỗi giao thức | `400 "HTTP/1.x request ... HTTP/2 only endpoint"` | Máy chủ chỉ nhận HTTP/2, trình duyệt dùng HTTP/1.1 khi không có TLS |
| Xóa khối `"Kestrel"` trong `appsettings.json` | Gọi tới cổng 5200 sẽ báo lỗi giao thức HTTP | `Internal ... HTTP_1_1_REQUIRED` | Không bật TLS thì Kestrel mặc định dùng HTTP/1.1, thiếu cấu hình ép `Http2` |
| Tắt máy chủ rồi chạy máy khách | Máy khách báo lỗi không kết nối được tới máy chủ | `Unavailable "Error connecting to subchannel."` | Máy chủ không chạy nên không có tiến trình lắng nghe |
| `.proto` máy khách đổi số thứ tự trường: `a = 2; b = 1` | Kết quả phép trừ và phép chia bị đảo ngược | `Subtract(10, 3) = -7, Divide(100, 4) = 0.04` | Protobuf truyền theo số thứ tự trường chứ không theo tên nên `A` và `B` bị đổi chỗ |
| `.proto` máy khách đổi tên trường: `so_thu_nhat = 1` | Vẫn chạy đúng kết quả nếu giữ nguyên số thứ tự `= 1` | `Subtract(10, 3) = 7` (đúng) | Tên trường chỉ phục vụ sinh mã cục bộ, không gửi qua mạng |
| Gọi `MultiplicationTable` với `Number = 10` (khi máy chủ giới hạn 1..9) | Máy chủ trả về lỗi tham số không hợp lệ | `InvalidArgument "So phai tu 1 den 9."` | Máy chủ kiểm tra đầu vào trước khi ghi luồng và ném `RpcException` |
| Đổi `rpc Add` thành `rpc Cong` ở máy chủ nhưng chưa sửa C# | Dự án máy chủ lỗi biên dịch do lệch phương thức | Lỗi build `CS0115 no suitable method found` | Lệch hợp đồng `.proto` và code C# bị phát hiện lúc biên dịch |