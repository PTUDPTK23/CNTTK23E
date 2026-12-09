# EduSubmit: REST nhận bài, gRPC chấm bài

Phần 3 của Bài 5 nằm độc lập trong thư mục này, không gộp vào `CalcGrpc`. Client bên ngoài dùng REST/JSON vì dễ tích hợp với trình duyệt và công cụ HTTP phổ biến. `Submission.GrpcApi` gọi `Grading.GrpcService` nội bộ bằng gRPC/HTTP/2; hợp đồng Protobuf sinh client và server stub từ cùng một file `.proto`.

## Kiến trúc và luồng dữ liệu

```text
Client bên ngoài -- REST/JSON --> Submission.GrpcApi :5000
                                      | DTO -> Protobuf/gRPC (HTTP/2)
                                      v
                               Grading.GrpcService :5101
                                      | GradeSubmissionReply
                                      v
                              kết quả JSON về client
```

`contracts/grading.proto` khai báo service `GradingService`, RPC unary `GradeSubmission` và các message trong namespace `EduSubmit.Grpc`. Grading service chỉ nhận HTTP/2 không TLS tại `http://localhost:5101`; REST API nhận HTTP tại cổng `5000`. `GradingUrl` trong `Submission.GrpcApi/appsettings.json` mặc định là `http://localhost:5101`.

## Build

Chạy từ thư mục `Bai 5`:

```powershell
dotnet build .\GrpcSubmissionSystem\GrpcSubmissionSystem.slnx
```

## Chạy API và gửi bài bằng PowerShell

Mở hai cửa sổ PowerShell riêng tại thư mục `Bai 5`:

```powershell
dotnet run --project .\GrpcSubmissionSystem\src\Grading.GrpcService\Grading.GrpcService.csproj --urls http://localhost:5101
```

```powershell
dotnet run --project .\GrpcSubmissionSystem\src\Submission.GrpcApi\Submission.GrpcApi.csproj --urls http://localhost:5000
```

Cửa sổ thứ ba gửi bài. Câu trả lời ngắn dưới 12 ký tự được 3 điểm; từ 12, 40, 80 ký tự sau `Trim()` lần lượt đạt 6, 8, 10 điểm.

```powershell
$short = @{ assignmentId = 501; studentId = 'student-001'; answerText = 'ngan gon' } | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri 'http://localhost:5000/api/submissions' -ContentType 'application/json' -Body $short

$long = @{ assignmentId = 501; studentId = 'student-001'; answerText = 'Distributed systems use gRPC internally for efficient service-to-service communication.' } | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri 'http://localhost:5000/api/submissions' -ContentType 'application/json' -Body $long
```

API trả JSON gồm `submissionId`, `score`, `feedback`, `grader`; cửa sổ grading ghi log mã bài nộp, bài tập, sinh viên và điểm.

## Gọi gRPC trực tiếp và kích thước payload

Khi grading service đang chạy:

```powershell
dotnet run --project .\GrpcSubmissionSystem\src\Submission.GrpcClient\Submission.GrpcClient.csproj
```

Console gọi `GradeSubmissionAsync`, tính byte Protobuf bằng `request.CalculateSize()` và cộng 5 byte frame gRPC; JSON UTF-8 được đo trên cùng request và gồm cả tên trường. Kết quả phụ thuộc chuỗi mẫu. Mốc slide để đối chiếu là JSON 134 B, Protobuf kèm frame 79 B (khoảng 59%); ví dụ 100 lần gọi có overhead có thể khoảng 81% kích thước JSON. Kích thước payload và thời gian gọi là hai phép đo riêng; so sánh kích thước không chứng minh gRPC luôn nhanh hơn.

Kết quả chạy console trong môi trường này: JSON 169 B, Protobuf 108 B, Protobuf cộng frame 113 B (66,9% kích thước JSON; nhỏ hơn 33,1%). Console nhận điểm 10/10 từ gRPC.

## Phá thử hệ thống

Các kết quả thực tế bên dưới được quan sát bằng ứng dụng đang chạy. Ca khai báo nhầm `GrpcServices` được giải thích tĩnh, không thay đổi project để cố ý làm hỏng build.

| Thao tác | Kết quả dự đoán | Kết quả thực tế | Giải thích |
|---|---|---|---|
| Tắt Grading.GrpcService, POST bài hợp lệ | HTTP 503 | **HTTP 503** | API chuyển lỗi kết nối gRPC thành 503. |
| Đặt `GradingUrl` thành `http://localhost:5999` | HTTP 503 | **HTTP 503** | Endpoint không có service; API biên trả 503. |
| Bỏ `answerText` | HTTP 400 | **HTTP 400**, JSON báo thiếu trường | API kiểm tra body trước khi gọi gRPC; không phát sinh 500. |
| Gửi JSON sai cú pháp | HTTP 400 | **HTTP 400** | ASP.NET Core không bind được body. |
| Thiếu Content-Type | HTTP 415 | **HTTP 415** | JSON input formatter từ chối media type mặc định. |
| Gọi GET thay vì POST | HTTP 405 | **HTTP 405** | Route chỉ khai báo POST. |
| Mở cổng 5101 bằng yêu cầu HTTP/1 kiểu trình duyệt | Không phải trang web; gRPC cần HTTP/2 | **Kết nối HTTP/1 bị đóng trước khi có HTTP status** | Listener chỉ nhận HTTP/2 và endpoint được thiết kế cho giao thức gRPC. |
| Chạy grading service với `Kestrel__EndpointDefaults__Protocols=Http1` | gRPC lỗi; REST API trả 503 | **HTTP 503** từ REST API | Đã chạy service với HTTP/1 và gửi REST; client gRPC thất bại như dự kiến. |
| Đặt nhầm `GrpcServices="Server"` trong project API | Build thiếu `GradingServiceClient` | **Chưa chạy phá thử** | Server stub không sinh client stub. Project API hiện khai báo đúng `Client`. |

## Các project

- `src/Grading.GrpcService`: dịch vụ chấm bài gRPC.
- `src/Submission.GrpcApi`: REST API và channel/client gRPC singleton trong DI.
- `src/Submission.GrpcClient`: console gọi gRPC và đo kích thước request.
- `contracts/grading.proto`: hợp đồng được khai báo trong cả ba project.
