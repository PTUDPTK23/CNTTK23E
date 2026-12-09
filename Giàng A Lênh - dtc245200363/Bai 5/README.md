# Bài 5 – gRPC

Đã tạo hai project thực hành theo bài giảng:

- [CalcGrpc](CalcGrpc/README.md) — ví dụ calculator gRPC, unary, streaming, `Sqrt`, deadline và cancellation.
- [GrpcSubmissionSystem](GrpcSubmissionSystem/README.md) — EduSubmit REST → gRPC cùng BT1–BT4, REST requests và hướng dẫn chạy.

## Bắt đầu nhanh

Cần .NET 10 SDK; lần build đầu có thể cần Internet để tải các gói NuGet.

1. Chạy `CalcGrpc/src/CalcGrpcService` tại cổng 5200, rồi ở terminal khác chạy `CalcGrpc/src/CalcGrpcClient`.
2. Chạy `GrpcSubmissionSystem/src/Grading.GrpcService` tại cổng 5101, sau đó chạy `GrpcSubmissionSystem/src/Submission.GrpcApi` tại cổng 5000.
3. Dùng `GrpcSubmissionSystem/requests.http` hoặc `Submission.GrpcClient` để gửi bài, xem lịch sử và benchmark.

Các lệnh PowerShell và ca thủ công nằm trong README từng solution. Nội dung trong PDF được xem là yêu cầu bài tập; các hướng dẫn giao tiếp lên lớp/nộp PR không được thực hiện ở đây.
