using System.Text;
using Library.Transfers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton(new ConnectionFactory { HostName = "localhost" });
builder.Services.AddHostedService<TransferWorker>();

using var host = builder.Build();
await host.RunAsync();
