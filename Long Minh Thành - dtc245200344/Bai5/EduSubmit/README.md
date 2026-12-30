# GrpcSubmissionSystem

Hệ thống nộp bài và chấm bài giả lập sử dụng **gRPC** trên .NET 10, gồm 3 project trong `GrpcSubmissionSystem.slnx`:

- `src/Grading.GrpcService` (`web`, cổng `5101`): gRPC server cung cấp `GradingService.GradeSubmission` (HTTP/2).
- `src/Submission.GrpcApi` (`web`, cổng `5000`): REST API (`POST /api/submissions`) nhận JSON, chuyển sang Protobuf để gọi gRPC sang `Grading.GrpcService`, rồi trả JSON về cho client.
- `src/Submission.GrpcClient` (`console`): gRPC client gọi trực tiếp `Grading.GrpcService` và đo kích thước gói tin JSON so với Protobuf.

## Cách chạy nhanh

```powershell
# Cửa sổ 1: dịch vụ chấm bài gRPC
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101

# Cửa sổ 2: REST API đóng vai trò gRPC client
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000

# Cửa sổ 3: gửi bài qua REST API
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions `
  -ContentType "application/json" `
  -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
```

Chạy client gRPC trực tiếp để đo kích thước JSON vs Protobuf:

```powershell
dotnet run --project src/Submission.GrpcClient
```

## Kết quả đối chiếu phá thử (Bước 8)

| Thao tác | Kết quả | Giải thích |
|---|---|---|
| Tắt `Grading.GrpcService` rồi gửi lại bài | `503` (`gRPC Unavailable` / `DeadlineExceeded`) | Dịch vụ nội bộ không phản hồi, API biên trả `503 ProblemDetails`. |
| Đổi `GradingUrl` sang cổng sai (vd. `5999`) | `503` | Sai địa chỉ dịch vụ nội bộ. |
| JSON thiếu `answerText` (trước khi sửa) | `500 ArgumentNullException` | Chuỗi trong Protobuf không chấp nhận giá trị `null`. |
| JSON hỏng / thiếu `Content-Type` / gọi `GET /api/submissions` | `400` / `415` / `405` | Xử lý chuẩn ở tầng REST của ASP.NET Core. |
| Gửi HTTP/1.1 tới `http://localhost:5101` | `400` | Endpoint Kestrel của gRPC chỉ bật `Http2`. |
| Xóa khối `Kestrel` HTTP/2 của `Grading.GrpcService` | API trả `503` (`gRPC Internal HTTP_1_1_REQUIRED`) | Dịch vụ gRPC thiếu cấu hình HTTP/2. |
| Đổi `GrpcServices="Server"` trong `Submission.GrpcApi` | Lỗi build (`GradingServiceClient` không tồn tại) | Chế độ `Server` chỉ sinh `GradingServiceBase`, không sinh client stub. |

## Lỗi giáo trình & cách đã sửa

- **Vấn đề**: Khi request JSON gửi tới `POST /api/submissions` thiếu trường `answerText` (hoặc truyền `null`), `SubmitAssignmentRequest.AnswerText` nhận giá trị `null`. Khi gán vào `new GradeSubmissionRequest { AnswerText = ... }`, lớp Protobuf sinh tự động gọi `ProtoPreconditions.CheckNotNull` và ném `System.ArgumentNullException`, khiến API trả về `500 Internal Server Error`.
- **Cách sửa trong `src/Submission.GrpcApi/Program.cs`**:
  - Cho phép `StudentId` và `AnswerText` trong `SubmitAssignmentRequest` là `string?`.
  - Chuẩn hóa giá trị mặc định bằng toán tử null-coalescing: `request.AnswerText ?? ""` (và `request.StudentId ?? ""`) trước khi tạo `StoredSubmission` và `GradeSubmissionRequest`. Nhờ vậy, khi thiếu `answerText`, `Grading.GrpcService` nhận chuỗi rỗng `""` (độ dài `0`) và chấm điểm `3` thay vì crash `500`.
  - *(Lựa chọn thay thế)*: Có thể kiểm tra `string.IsNullOrWhiteSpace(request.AnswerText)` ở endpoint `POST /api/submissions` và trả `400 Bad Request` nếu yêu cầu bắt buộc nhập nội dung bài làm.
