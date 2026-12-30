using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Messaging;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

var port = 5000;
if (int.TryParse(Environment.GetEnvironmentVariable("SERVER_PORT"), out var envPort) && envPort > 0)
{
    port = envPort;
}

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(port, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqMaterialPublisher>();

var app = builder.Build();

app.MapGrpcService<MaterialIssueGrpcService>();

Console.WriteLine($"Dịch vụ gRPC cấp vật tư đang lắng nghe tại http://localhost:{port} (HTTP/2)");
app.Run();
