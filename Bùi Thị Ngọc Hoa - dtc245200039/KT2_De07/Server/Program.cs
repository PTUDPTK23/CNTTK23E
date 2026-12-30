using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình Kestrel dùng HTTP/2 cho gRPC qua http:// (không cần HTTPS)
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, o => o.Protocols = HttpProtocols.Http2);
});

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<TransferService>();
app.MapGet("/", () => "gRPC Library Transfer Service is running.");

app.Run();