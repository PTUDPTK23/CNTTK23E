using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

var builder = WebApplication.CreateBuilder(args);

var grpcPort = builder.Configuration.GetValue<int?>("Grpc:Port") ?? 5057;
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(grpcPort, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection("RabbitMQ"));
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGrpcService<TransferService>();
app.MapGet("/", () => "gRPC Book Transfer Server is running over HTTP/2. Use a gRPC client to call Transfer.TransferBooks.");

Console.WriteLine($"[SERVER] gRPC Server đang lắng nghe HTTP/2 tại http://localhost:{grpcPort}");

await app.RunAsync();
