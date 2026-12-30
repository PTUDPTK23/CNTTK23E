using Library.Transfers;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(kestrel =>
    kestrel.ListenLocalhost(5000, endpoint => endpoint.Protocols = HttpProtocols.Http2));
builder.Services.AddGrpc();
builder.Services.AddSingleton(new ConnectionFactory { HostName = "localhost" });

var app = builder.Build();
app.MapGrpcService<BookTransferService>();
app.Run();
