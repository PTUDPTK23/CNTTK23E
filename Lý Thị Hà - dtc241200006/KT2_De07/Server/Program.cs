using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Messaging;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

var port = int.TryParse(Environment.GetEnvironmentVariable("GRPC_PORT"), out var parsedPort)
    ? parsedPort
    : 5001;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(port, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqTransferPublisher>();

var app = builder.Build();

app.MapGrpcService<LibraryTransferGrpcService>();

Console.WriteLine($"[Server] Dịch vụ gRPC điều chuyển sách đang lắng nghe (HTTP/2) tại http://localhost:{port}");
app.Run();
