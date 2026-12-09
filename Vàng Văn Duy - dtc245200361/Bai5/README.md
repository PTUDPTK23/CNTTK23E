# BÀI 5 – gRPC

Bài 5 gồm hai project minh họa giao tiếp gRPC bằng Protocol Buffers:

- `CalcGrpc`: service tính toán với các RPC unary và server streaming.
- `GrpcSubmissionSystem`: service chấm bài gRPC, REST API chuyển tiếp bài nộp và client đo kích thước payload.

Yêu cầu: Windows 10/11 và .NET SDK 10. Các lệnh dưới đây chạy trong PowerShell từ thư mục `Bai5`. `dotnet restore` tải các package NuGet cần thiết.

## 1. CalcGrpc – tính toán và streaming

### Build

```powershell
dotnet restore .\CalcGrpc\CalcGrpc.slnx
dotnet build .\CalcGrpc\CalcGrpc.slnx
```

### Chạy service và client

Mở terminal thứ nhất để chạy gRPC service:

```powershell
dotnet run --project .\CalcGrpc\src\CalcGrpcService --launch-profile http
```

Service lắng nghe tại `http://localhost:5200`. Mở terminal thứ hai để chạy client:

```powershell
dotnet run --project .\CalcGrpc\src\CalcGrpcClient -- http://localhost:5200
```

Client thử `Add`, `Subtract`, `Multiply`, `Divide` và server streaming `MultiplicationTable`. Client cũng minh họa lỗi chia cho 0, deadline hết hạn và cancellation.

## 2. GrpcSubmissionSystem – chấm bài qua gRPC

### Build

```powershell
dotnet restore .\GrpcSubmissionSystem\GrpcSubmissionSystem.slnx
dotnet build .\GrpcSubmissionSystem\GrpcSubmissionSystem.slnx
```

### Chạy các service

Mở terminal thứ nhất để chạy grading service trên cổng `5101`:

```powershell
dotnet run --project .\GrpcSubmissionSystem\src\Grading.GrpcService -- --urls http://localhost:5101
```

Mở terminal thứ hai để chạy REST API trên cổng `5000`:

```powershell
dotnet run --project .\GrpcSubmissionSystem\src\Submission.GrpcApi -- --urls http://localhost:5000
```

API nhận `POST /api/submissions`, gọi grading service qua gRPC với deadline 3 giây và trả kết quả. Nếu gRPC gặp lỗi, API trả HTTP 503. OpenAPI được cung cấp tại `http://localhost:5000/openapi/v1.json`.

### Kiểm thử REST

Mở `GrpcSubmissionSystem\src\Submission.GrpcApi\requests.http` trong VS Code và chọn **Send Request**, hoặc gửi request bằng PowerShell:

```powershell
Invoke-RestMethod `
  -Uri 'http://localhost:5000/api/submissions' `
  -Method Post `
  -ContentType 'application/json' `
  -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
```

Service chấm theo độ dài câu trả lời sau khi `Trim()`:

| Độ dài | Điểm |
|---|---:|
| Từ 80 ký tự | 10 |
| Từ 40 ký tự | 8 |
| Từ 12 ký tự | 6 |
| Còn lại | 3 |

### Gọi gRPC trực tiếp và đo payload

Khi grading service đang chạy, mở terminal khác:

```powershell
dotnet run --project .\GrpcSubmissionSystem\src\Submission.GrpcClient -- http://localhost:5101
```

Client gọi `GradeSubmission` trực tiếp và so sánh kích thước JSON với Protobuf. Với câu trả lời mặc định, kết quả đã kiểm thử là:

| Dữ liệu | JSON | Protobuf (gồm 5 byte framing gRPC) |
|---|---:|---:|
| Request | 134 byte | 79 byte |
| Response | 127 byte | 84 byte |
| Tổng | 261 byte | 163 byte |

Kích thước thay đổi nếu nội dung request hoặc response thay đổi.
