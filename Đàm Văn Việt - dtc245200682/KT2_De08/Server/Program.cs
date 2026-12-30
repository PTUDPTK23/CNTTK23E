using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server;
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.ListenLocalhost(5000, l => l.Protocols = HttpProtocols.Http2));
builder.Services.AddGrpc();
var app = builder.Build();
app.MapGrpcService<MaterialGrpcService>();
app.Run();
