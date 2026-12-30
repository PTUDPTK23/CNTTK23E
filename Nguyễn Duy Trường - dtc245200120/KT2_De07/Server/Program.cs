using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

Console.OutputEncoding = System.Text.Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5051, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();
app.MapGrpcService<LibraryTransferService>();
Console.WriteLine("[Server] gRPC Server dang lang nghe HTTP/2 tai http://localhost:5051");
app.Run();
