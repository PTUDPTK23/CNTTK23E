using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHostedService<MaterialsWorker>();

var host = builder.Build();

await host.RunAsync();



