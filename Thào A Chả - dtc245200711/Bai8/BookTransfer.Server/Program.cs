using BookTransfer.Server.Services;

var builder = WebApplication.CreateBuilder(args);

// Yêu cầu 2: Đăng ký dịch vụ gRPC
builder.Services.AddGrpc();

var app = builder.Build();

// Yêu cầu 2: Ánh xạ dịch vụ gRPC
app.MapGrpcService<BookTransferServiceImpl>();
app.MapGet("/", () => "BookTransfer gRPC Service is running. Use a gRPC client to communicate.");

app.Run();
