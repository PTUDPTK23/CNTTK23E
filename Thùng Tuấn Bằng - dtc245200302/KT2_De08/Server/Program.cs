using Server.Services;

var builder = WebApplication.CreateBuilder(args);

// Dang ky gRPC va RabbitMQ publisher
builder.Services.AddGrpc();
builder.Services.AddSingleton<IRabbitMqPublisher, RabbitMqPublisher>();

var app = builder.Build();

// Anh xa dich vu gRPC
app.MapGrpcService<MaterialsGrpcService>();
app.MapGet("/", () => "Materials gRPC Service dang chay. Hay su dung Client de goi IssueMaterials.");

app.Run();
