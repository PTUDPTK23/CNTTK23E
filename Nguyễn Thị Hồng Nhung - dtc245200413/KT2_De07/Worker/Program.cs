using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHostedService<TransferWorker>();

using var host = builder.Build();

await host.RunAsync();