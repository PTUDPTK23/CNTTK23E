using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình Kestrel hỗ trợ HTTP/2 cho gRPC trên http://localhost:5000
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

// Yêu cầu 2: Đăng ký gRPC
builder.Services.AddGrpc();

var app = builder.Build();

// Yêu cầu 2: Ánh xạ dịch vụ gRPC
app.MapGrpcService<MaterialIssuanceService>();
app.MapGet("/", () => "Workshop Materials gRPC Server is running.");

app.Run();
