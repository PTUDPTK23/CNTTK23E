using Grpc.AspNetCore.Server;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Materials.GrpcServer.Services;

var builder = WebApplication.CreateBuilder(args);

// Dùng HTTP/2 không mã hóa trong môi trường thực hành localhost.
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listenOptions =>
        listenOptions.Protocols = HttpProtocols.Http2);
});

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<MaterialsService>();
app.MapGet("/", () => "Materials gRPC Server is running.");

app.Run();
