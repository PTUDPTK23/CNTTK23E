using Server.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<BookTransferServiceImpl>();
app.MapGet("/", () => "Dieu chuyen sach gRPC service dang chay.");
app.Run();