
using RabbitMQ.Client;
using TaskProcessor;

var builder = Host.CreateApplicationBuilder(args);

// Đăng ký kết nối RabbitMQ
builder.Services.AddSingleton<IConnection>(_ =>
{
    var factory = new ConnectionFactory
    {
        HostName = builder.Configuration["RabbitMQ:HostName"]
                   ?? "localhost",

        AutomaticRecoveryEnabled = true,

        NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
    };

    return factory.CreateConnectionAsync()
        .GetAwaiter()
        .GetResult();
});

// Đăng ký Worker Service
builder.Services.AddHostedService<QueueWorker>();

// Khởi chạy ứng dụng
var host = builder.Build();

host.Run();
