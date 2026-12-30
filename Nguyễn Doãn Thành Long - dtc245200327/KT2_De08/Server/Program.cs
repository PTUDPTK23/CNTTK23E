// Sinh viên: Nguyễn Doãn Thành Long - MSSV: dtc245200327 - Mã đề 08
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

// gRPC không dùng TLS cần cổng chạy HTTP/2
builder.WebHost.ConfigureKestrel(options =>
    options.ListenLocalhost(5001, listen => listen.Protocols = HttpProtocols.Http2));

// Một kết nối RabbitMQ dùng chung cho cả dịch vụ
var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();

builder.Services.AddSingleton<IConnection>(connection);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<WorkshopMaterialsService>();
await app.RunAsync();
