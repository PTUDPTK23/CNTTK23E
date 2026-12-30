using System.Text;
using Workshop.Server;
using Workshop.Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

var rabbitHost = builder.Configuration["RabbitMq:HostName"] ?? "localhost";
builder.Services.AddSingleton(new RabbitMqPublisher(rabbitHost));
builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<MaterialsServiceImpl>();
app.MapGet("/", () => "Workshop Materials gRPC Server is running.");

app.Run();
