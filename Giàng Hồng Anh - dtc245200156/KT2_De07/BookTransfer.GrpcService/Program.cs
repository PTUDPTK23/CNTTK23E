using BookTransfer.GrpcService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<LibraryTransferService>();
app.MapGet("/", () => "gRPC Library Transfer Service đang chạy.");

app.Run();