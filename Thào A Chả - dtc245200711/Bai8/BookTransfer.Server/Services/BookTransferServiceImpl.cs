using System.Text;
using System.Text.Json;
using BookTransfer.Grpc;
using Grpc.Core;
using RabbitMQ.Client;

namespace BookTransfer.Server.Services;

public class BookTransferServiceImpl : BookTransferService.BookTransferServiceBase
{
    private const string QueueName = "library.transfers";
    private readonly ILogger<BookTransferServiceImpl> _logger;
    private readonly IConfiguration _configuration;

    public BookTransferServiceImpl(
        ILogger<BookTransferServiceImpl> logger,
        IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        // Yêu cầu 4: Kiểm tra dữ liệu đầu vào trước khi gửi thông điệp
        if (string.IsNullOrWhiteSpace(request.BookCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã đầu sách không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        // Yêu cầu 5: Sinh mã phiếu mới và tạo thông điệp JSON
        var ticketId = $"TRF-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var bookCode = request.BookCode.Trim();

        var message = new
        {
            ticketId,
            bookCode,
            quantity = request.Quantity
        };

        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        // Yêu cầu 6: Khai báo hàng đợi library.transfers và gửi qua default exchange
        var hostName = _configuration["RabbitMQ:HostName"] ?? "localhost";
        var factory = new ConnectionFactory { HostName = hostName };

        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: context.CancellationToken);

        _logger.LogInformation(
            "Đã gửi phiếu điều chuyển {TicketId} (Đầu sách: {BookCode}, Số bản: {Quantity}) vào hàng đợi {QueueName}.",
            ticketId, bookCode, request.Quantity, QueueName);

        // Chỉ trả phản hồi thành công sau khi thao tác gửi hoàn tất
        return new TransferBooksReply
        {
            TicketId = ticketId
        };
    }
}
