using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureEndpointDefaults(listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqTransferPublisher>();

var app = builder.Build();

app.MapGrpcService<BookTransferGrpcService>();
app.MapGet("/", () => "Dịch vụ gRPC điều chuyển sách đang hoạt động.");

app.Run();
