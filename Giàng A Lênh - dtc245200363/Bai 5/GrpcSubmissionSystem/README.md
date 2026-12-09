# EduSubmit gRPC

Hai ứng dụng trong thư mục bài thực hành:

- `../CalcGrpc`: ví dụ gRPC thuần C#, bốn phép tính unary, `Sqrt`, bảng cửu chương và đếm ngược server-streaming, deadline, hủy và mã lỗi.
- Solution này: API REST cổng 5000 gọi dịch vụ chấm gRPC HTTP/2 cổng 5101; có lịch sử BT1, theo dõi BT2, so sánh BT3 và hợp đồng thông báo BT4.

## Chạy

Cần .NET 10 SDK và truy cập NuGet ở lần restore đầu.

```powershell
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101
```

Mở terminal thứ hai:

```powershell
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000
```

Gửi bài bằng `requests.http` hoặc lệnh sau:

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType 'application/json' -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
Invoke-RestMethod http://localhost:5000/api/submissions/history/SV001
```

Console gọi gRPC trực tiếp, đọc lịch sử và chạy 100 lần so sánh REST/gRPC:

```powershell
dotnet run --project src/Submission.GrpcClient
```

Theo dõi bài mới của một sinh viên (chạy ở terminal riêng, dừng bằng Ctrl+C):

```powershell
dotnet run --project src/Submission.GrpcClient -- --watch SV001
```

Gửi thông báo BT4:

```powershell
dotnet run --project src/Submission.GrpcClient -- --notify SV001
```

## Thiết kế theo 5 câu hỏi

1. **Ranh giới:** client bên ngoài gọi REST/JSON ở `Submission.GrpcApi`; dịch vụ này gọi `Grading.GrpcService` nội bộ bằng gRPC vì cần nhận điểm trước khi trả kết quả.
2. **Thủ tục:** `GradeSubmission` và `GetSubmissionHistory` là unary; `WatchSubmissions` là server-streaming vì một lần đăng ký nhận nhiều bài được chấm theo thời gian.
3. **Thông điệp:** `grading.proto` khai báo rõ trường và field number. Số đã phát hành không được đổi; nếu bỏ trường cần `reserved` trước khi tái sử dụng số.
4. **Lỗi/thời gian:** dữ liệu REST sai trả 400; lời gọi nội bộ có deadline 3 giây và `RequestAborted`; dịch vụ gRPC lỗi/quá hạn trả 503 thay vì 500.
5. **Kết nối:** hợp đồng do project Grading sở hữu; project Grading sinh server, API và console sinh client. URL lấy từ `GradingUrl` trong cấu hình.

## Các bài mở rộng

- **BT1 (bắt buộc):** `GetSubmissionHistory` dùng đúng tên, kiểu và field number được yêu cầu. Dữ liệu lưu trong bộ nhớ của tiến trình Grading; khởi động lại dịch vụ sẽ xóa lịch sử.
- **BT2:** `WatchSubmissions` đẩy `GradeRecord` cho đúng `student_id`. Gỡ lỗi stream cần chạy client sống lâu, theo dõi log hai phía và xử lý hủy/deadline; unary chỉ cần quan sát một phản hồi.
- **BT3:** `POST /api/grading` chạy cùng công thức chấm như gRPC. Client thực hiện 100 lần mỗi giao thức. Bộ đếm là tổng body JSON và payload Protobuf cộng khung gRPC 5 byte mỗi chiều; không tính TCP/TLS/HTTP headers. Vì vậy các số này là so sánh payload ước lượng, không phải phép đo toàn bộ byte trên socket. Thời gian trên cùng máy có thể dao động và gRPC không nhất thiết nhanh hơn.
- **BT4:** `notification.proto` có unary `SendNotification` (cần ACK nhận) và server-streaming `WatchNotifications` (một đăng ký, nhiều thông báo). Enum có giá trị 0 mặc định như proto3 yêu cầu.

## Ca kiểm tra thủ công

`requests.http` có GET `/`, gửi bài thường, câu trả lời ngắn, thiếu trường, JSON hỏng, lịch sử và ghi chú ca tắt Grading để nhận 503. Có thể thử trực tiếp `http://localhost:5101/`; dịch vụ gRPC chỉ nhận HTTP/2 nên trình duyệt HTTP/1.1 không phải client kiểm tra hợp lệ.

CalcGrpc có các ca phá thử theo bài giảng: tắt server (Unavailable), chia 0 / căn số âm (InvalidArgument), deadline hết, hủy lời gọi, cổng HTTP/2 và thay đổi field number. Không commit thư mục `bin/` hay `obj/`.

## Đo kích thước ví dụ

Trong ví dụ của bài giảng, yêu cầu JSON là 134 B và Protobuf gồm khung là 79 B, tức gRPC payload chiếm khoảng 59% kích thước JSON. Con số phụ thuộc nội dung; kết quả client benchmark sẽ phản ánh đúng dữ liệu đang gửi và phần đo được.
