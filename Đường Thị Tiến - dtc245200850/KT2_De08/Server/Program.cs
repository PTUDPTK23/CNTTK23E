using System.Text;
using System.Text.Json;
using Grpc.Core;
using MaterialsApp;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình Server chạy cổng 5051 với HTTP/2 (đặt ở đây, KHÔNG đặt trong AddGrpc)
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5051, o => o.Protocols = HttpProtocols.Http2);
});

// Yêu cầu 2: Đăng ký gRPC
builder.Services.AddGrpc();

var app = builder.Build();

// Yêu cầu 2: Ánh xạ dịch vụ
app.MapGrpcService<MaterialServiceImpl>();
app.MapGet("/", () => "gRPC Material Service is running...");

app.Run();

public class MaterialServiceImpl : MaterialService.MaterialServiceBase
{
    private const string QueueName = "workshop.materials";

    public override async Task<IssueMaterialsReply> IssueMaterials(
        IssueMaterialsRequest request,
        ServerCallContext context)
    {
        // Yêu cầu 4: Kiểm tra dữ liệu hợp lệ trước khi gửi thông điệp
        if (string.IsNullOrWhiteSpace(request.ItemCode) || request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã mặt hàng không được để trống và số lượng phải lớn hơn hoặc bằng 1."));
        }

        // Yêu cầu 5: Sinh mã phiếu mới và tạo thông điệp JSON
        var ticketId = Guid.NewGuid().ToString("N");
        var payload = new
        {
            TicketId = ticketId,
            ItemCode = request.ItemCode.Trim(),
            Quantity = request.Quantity
        };
        var json = JsonSerializer.Serialize(payload);
        var body = Encoding.UTF8.GetBytes(json);

        // Yêu cầu 6: Khai báo hàng đợi và gửi qua default exchange (RabbitMQ.Client 7.1.2)
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var properties = new BasicProperties { Persistent = true };

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body);

        // Chỉ trả phản hồi thành công sau khi gửi hoàn tất
        return new IssueMaterialsReply
        {
            TicketId = ticketId
        };
    }
}