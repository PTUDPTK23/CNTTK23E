using Library.GrpcServer.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<LibraryGrpcService>();
app.MapGet("/", () => "Library Transfer gRPC Server is running.");

app.Run();
