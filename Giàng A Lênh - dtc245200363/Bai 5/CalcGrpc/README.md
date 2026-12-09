# CalcGrpc

Ví dụ gRPC calculator cho .NET 10: `Add`, `Subtract`, `Multiply`, `Divide`, căn bậc hai, bảng cửu chương server-streaming, đếm ngược server-streaming, lỗi `InvalidArgument`, deadline và hủy lời gọi.

Chạy dịch vụ ở terminal thứ nhất:

```powershell
dotnet run --project src/CalcGrpcService --urls http://localhost:5200
```

Ở terminal thứ hai:

```powershell
dotnet run --project src/CalcGrpcClient -- http://localhost:5200
```

HTTP không TLS được cấu hình chỉ dùng HTTP/2 trong `appsettings.json`; vì vậy mở URL này bằng trình duyệt HTTP/1.1 không phải cách gọi gRPC.

Hợp đồng ở `src/CalcGrpcService/Protos/calculator.proto`. Server sinh `CalculatorBase`; client sinh `CalculatorClient`. Không sửa mã sinh trong `obj/`.
