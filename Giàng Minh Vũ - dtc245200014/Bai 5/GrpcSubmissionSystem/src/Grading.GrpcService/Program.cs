using Grading.GrpcService.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<GradingService>();
app.MapGet("/", () => Results.Text("Grading gRPC endpoint. Use an HTTP/2 gRPC client."));
app.Run();
