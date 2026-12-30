using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5001, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton(_ => new RabbitMqMaterialPublisher("localhost"));

var app = builder.Build();

app.MapGrpcService<MaterialsGrpcService>();

app.Run();
