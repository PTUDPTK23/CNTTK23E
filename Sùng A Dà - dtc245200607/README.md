# Bài 5 - Sùng A Dà (dtc245200607)

Bài nộp gồm hai project gRPC:

- `CalcGrpc`: các phép tính unary, xử lý deadline/cancellation, bảng nhân server streaming và bài căn bậc hai/countdown.
- `EduSubmit`: API JSON gọi dịch vụ chấm bài gRPC, lịch sử, streaming bài mới, notification và đo payload 100 lần gọi.

## CalcGrpc

Mở hai terminal tại thư mục này.

Terminal 1:

```powershell
cd ".\CalcGrpc"
dotnet run --project .\src\CalcGrpcService --urls http://localhost:5200
```

Terminal 2:

```powershell
cd ".\CalcGrpc"
dotnet run --project .\src\CalcGrpcClient -- http://localhost:5200
```

## EduSubmit

Mở ba terminal tại thư mục này.

Terminal 1:

```powershell
cd ".\EduSubmit"
dotnet run --project .\src\Grading.GrpcService --urls http://localhost:5101
```

Terminal 2:

```powershell
cd ".\EduSubmit"
dotnet run --project .\src\Submission.GrpcApi --urls http://localhost:5000
```

Terminal 3:

```powershell
cd ".\EduSubmit"
dotnet run --project .\src\Submission.GrpcClient -- http://localhost:5000 http://localhost:5101
```

Xem README trong từng project để biết thêm chi tiết. Cả hai solution dùng `net11.0`.
