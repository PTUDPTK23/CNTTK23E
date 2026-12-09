# Bài 5 — gRPC

Lê Hải Anh — dtc245200851

## CalcGrpc

Đã thực hiện bước 1–8 của CalcGrpc. Hai project build thành công với 0 warning và 0 lỗi. Chạy thử nhận Add = 30, Subtract = 7, Multiply = 56, Divide = 25. Các ca lỗi nhận InvalidArgument, DeadlineExceeded và Cancelled. Bảng 7 nhận 10 dòng, bảng 9 với deadline 700 ms nhận 4 dòng rồi DeadlineExceeded.

Trong thư mục CalcGrpc, mở hai terminal và chạy lần lượt.

```powershell
dotnet run --project src/CalcGrpcService --urls http://localhost:5200
dotnet run --project src/CalcGrpcClient -- http://localhost:5200
```

Máy chủ dùng GrpcServices="Server" để sinh lớp cơ sở. Máy khách dùng GrpcServices="Client" để sinh stub gọi dịch vụ. Hai project dùng chung calculator.proto. Kestrel cấu hình Http2 để gRPC hoạt động trên HTTP không TLS. Số thứ tự trường xác định dữ liệu trên dây, cần giữ nguyên khi phát triển hợp đồng.

## Phần đang bổ sung

EduSubmit gRPC, requests.http và các minh chứng còn lại chưa hoàn tất trong bản này.
