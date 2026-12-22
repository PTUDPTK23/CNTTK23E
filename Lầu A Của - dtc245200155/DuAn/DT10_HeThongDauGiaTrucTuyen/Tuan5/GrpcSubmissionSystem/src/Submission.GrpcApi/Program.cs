using EduSubmit.Grpc;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(sp =>
    new GradingService.GradingServiceClient(sp.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.GrpcApi",
    status = "running",
    gradingUrl
}));

app.Run();
