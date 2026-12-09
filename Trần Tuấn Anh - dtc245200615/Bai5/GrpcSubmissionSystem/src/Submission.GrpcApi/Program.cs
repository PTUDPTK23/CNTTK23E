var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => "Submission.GrpcApi dang chay.");
app.Run();
