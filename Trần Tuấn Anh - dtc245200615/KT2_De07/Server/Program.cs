using Microsoft.AspNetCore.Server.Kestrel.Core;
using Library.Server;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.ListenLocalhost(5000, listen => listen.Protocols = HttpProtocols.Http2));
builder.Services.AddGrpc();
var app = builder.Build();
app.MapGrpcService<LibraryTransferService>();
app.MapGet("/", () => "Library gRPC server. Use a gRPC client.");
app.Run();
