// Sinh viên: Nguyễn Doãn Thành Long - MSSV: dtc245200327 - Mã đề 08
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Worker;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<MaterialsWorker>();
using var host = builder.Build();
host.Run();
