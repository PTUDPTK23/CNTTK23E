
using EduSubmit.Grpc;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

// Lay dia chi GradingService tu appsettings.json
var gradingUrl = builder.Configuration["GradingUrl"]
    ?? "http://localhost:5101";

// Dang ky GrpcChannel
builder.Services.AddSingleton(_ =>
    GrpcChannel.ForAddress(gradingUrl));

// Dang ky GradingServiceClient
builder.Services.AddSingleton(provider =>
{
    var channel = provider.GetRequiredService<GrpcChannel>();
    return new GradingService.GradingServiceClient(channel);
});

var app = builder.Build();

app.MapGet("/", () => "Submission gRPC API is running!");

app.Run();
