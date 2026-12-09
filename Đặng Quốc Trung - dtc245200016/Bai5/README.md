# Bài thực hành 5 - gRPC

- Họ tên: Đặng Quốc Trung
- MSSV: dtc245200016
- Lớp: CNTT K23E
- SDK: .NET 10.0.102

## Kết quả REST gọi gRPC

`Submission.GrpcApi` nhận JSON ở cổng 5000, đổi sang `GradeSubmissionRequest` và gọi thật `Grading.GrpcService` ở cổng 5101. Kết quả chạy ngày 09/12/2026:

| Ca kiểm tra | Độ dài sau `Trim()` | Submission ID | Điểm | Grader |
|---|---:|---:|---:|---|
| Câu trả lời mẫu | 60 | 1002 | 8 | Grading.GrpcService |
| `ok` | 2 | 1003 | 3 | Grading.GrpcService |
| Câu trả lời trung bình | 20 | 1004 | 6 | Grading.GrpcService |
| Chuỗi 80 ký tự | 80 | 1005 | 10 | Grading.GrpcService |

Máy chủ chấm bài đã ghi log tương ứng cho cả bốn lần gọi: `[Grading] cham bai ...`.
