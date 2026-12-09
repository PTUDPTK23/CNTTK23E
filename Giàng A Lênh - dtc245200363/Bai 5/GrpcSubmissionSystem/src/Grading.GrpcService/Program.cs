using Grading.GrpcService.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();
builder.Services.AddSingleton<NotificationHub>();
var app = builder.Build();
app.MapGrpcService<GradingService>();
app.MapGrpcService<NotificationService>();
app.MapGet("/", () => "Grading.GrpcService dang chay (HTTP/2 gRPC).\n");
app.Run();
