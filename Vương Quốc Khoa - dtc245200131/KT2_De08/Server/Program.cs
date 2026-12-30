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

if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]) &&
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls("http://localhost:5000");
}

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGrpcService<MaterialGrpcService>();
app.MapGet("/", () => "Dịch vụ gRPC Cấp vật tư cho xưởng đang hoạt động.");

app.Run();
