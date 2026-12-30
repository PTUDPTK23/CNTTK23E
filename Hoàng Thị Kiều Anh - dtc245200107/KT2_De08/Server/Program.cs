using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(60813, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton(_ => new RabbitMqPublisher("localhost"));

var app = builder.Build();

app.MapGrpcService<MaterialGrpcService>();
app.MapGet("/", () => "Dịch vụ gRPC cấp vật tư cho xưởng đang chạy. Vui lòng sử dụng gRPC client.");

app.Run();
