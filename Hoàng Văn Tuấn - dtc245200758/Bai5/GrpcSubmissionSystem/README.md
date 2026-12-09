# Bai 5 - gRPC EduSubmit

## Cau truc

- `src/Grading.GrpcService`: may chu gRPC, cong 5101, HTTP/2, Protobuf.
- `src/Submission.GrpcApi`: REST gateway, cong 5000, goi Grading gRPC voi deadline 3 giay.
- `src/Submission.GrpcClient`: may khach console, goi truc tiep va do kich thuoc JSON/Protobuf.

## CalcGrpc

Tai cac buoc Lap trinh:

- `dotnet run --project src/CalcGrpcService --urls http://localhost:5200`
- `dotnet run --project src/CalcGrpcClient -- http://localhost:5200`

`Calculator` co 4 unary, server streaming bang cuu chuong, `Sqrt`, va `Countdown`.

## EduSubmit gRPC

```powershell
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000
dotnet run --project src/Submission.GrpcClient -- http://localhost:5101
```

Goi REST:

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
Invoke-RestMethod -Uri http://localhost:5000/api/submissions/history/SV001
```

## 5 cau hoi thiet ke

1. Ranh gioi: API ngoai goi REST, API noi goi Grading gRPC; can ket qua diem ngay.
2. Thuc tuc: unary `GradeSubmission`, unary `GetSubmissionHistory`, server streaming `WatchSubmissions`.
3. Thong diep: request co 4 truong, reply co 4 truong; field number tu 1 va khong doi sau phat hanh.
4. Loi va thoi gian: deadline 3 giay, `Unavailable`/deadline duoc doi thanh HTTP 503; du lieu sai dung `InvalidArgument`.
5. Ket noi: `GradingUrl` cau hinh toi 5101; `grading.proto` dung chung boi server va hai client.

## Server/Client

- `GrpcServices="Server"` sinh `GradingServiceBase` de ke thua.
- `GrpcServices="Client"` sinh `GradingServiceClient` de goi.
- Chi co mot ban `grading.proto`, ca hai ben build lai khi hop dong thay doi.

## Kich thuoc JSON va Protobuf

Phan noi dung cung mot GradeSubmissionRequest co the duoc do bang `CalculateSize()`:

- REST/JSON: sanh so kich thuoc chuoi JSON UTF-8.
- gRPC: `CalculateSize() + 5` byte khung gRPC.

## Phá thử

| Thao tac | Du doan | Ket qua that | Giai thich |
|---|---|---|---|
| Mo http://localhost:5101 tren trinh duyet | HTTP 400 | Can xac nhan khi chay | Dich vu chi nhan HTTP/2 |
| Tat dich vu cham roi goi API | HTTP 503 | Can xac nhan khi chay | Lop REST bat RpcException va tra 503 |
| Xoa Kestrel Http2 | HTTP/1.1_REQUIRED | Can xac nhan khi chay | Khong TLS can ep Protocols=Http2 |
| Goi GetHistory voi student_id rong | InvalidArgument | 400 qua REST | Dich vu kiem tra du lieu dau vao |
| Doi field number trong .proto | Du lieu sai am tham | Thay doi can dong bo ca hai ben | Khong doi field number da phat hanh |
