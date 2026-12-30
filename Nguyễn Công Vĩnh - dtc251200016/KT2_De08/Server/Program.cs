var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();                  // dòng A
var app = builder.Build();
app.MapGrpcService<MaterialsService>();     // dòng B
app.Run();

