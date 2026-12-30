using Microsoft.AspNetCore.Server.Kestrel.Core;
using Workshop.Materials.Server;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5001, listenOptions => listenOptions.Protocols = HttpProtocols.Http2);
});
builder.Services.AddGrpc();
builder.Services.AddSingleton<MaterialPublisher>();

var app = builder.Build();
app.MapGrpcService<MaterialsGrpcService>();
app.MapGet("/", () => "Materials gRPC service is running.");

try
{
    // Resolve the publisher at startup so a missing RabbitMQ instance is reported immediately.
    _ = app.Services.GetRequiredService<MaterialPublisher>();
    await app.RunAsync();
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Không thể khởi động gRPC server: {exception.Message}");
}
