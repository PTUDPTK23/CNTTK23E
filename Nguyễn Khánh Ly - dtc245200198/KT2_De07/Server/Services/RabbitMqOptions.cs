using RabbitMQ.Client;

namespace Server.Services;

/// <summary>
/// Cấu hình kết nối RabbitMQ cho gRPC Server.
/// </summary>
public sealed class RabbitMqOptions
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = ConnectionFactory.DefaultUser;
    public string Password { get; set; } = ConnectionFactory.DefaultPass;
    public string QueueName { get; set; } = "library.transfers";
}
