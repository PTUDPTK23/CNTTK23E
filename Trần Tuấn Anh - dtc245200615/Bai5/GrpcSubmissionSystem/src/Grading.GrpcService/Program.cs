var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => "Grading.GrpcService dang chay.");
app.Run();
