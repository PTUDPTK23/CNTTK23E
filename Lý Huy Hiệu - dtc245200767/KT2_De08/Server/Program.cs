using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình Kestrel lắng nghe HTTP/2 không mã hóa trên cổng 5000 cho gRPC
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

// Đăng ký dịch vụ gRPC và bộ gửi thông điệp RabbitMQ
builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

// Ánh xạ dịch vụ gRPC MaterialGrpcService
app.MapGrpcService<MaterialGrpcService>();
app.MapGet("/", () => "Máy chủ gRPC cấp vật tư cho xưởng đang chạy trên http://localhost:5000 (HTTP/2).");

app.Run();
