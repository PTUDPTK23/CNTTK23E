using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureEndpointDefaults(listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGrpcService<MaterialGrpcService>();

app.Run();
