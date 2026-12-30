using System.Text;
using System.Text.Json;
using Grpc.Core;
using LibraryTransfer.Grpc;
using RabbitMQ.Client;

namespace Server.Services;

public class BookTransferService : BookTransfer.BookTransferBase
{
    private const string QueueName = "library.transfers";
    private readonly ILogger<BookTransferService> _logger;

    public BookTransferService(ILogger<BookTransferService> logger)
    {
        _logger = logger;
    }

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request, ServerCallContext context)
    {
        // Yêu cầu 4: Kiểm tra dữ liệu đầu vào
        if (string.IsNullOrWhiteSpace(request.BookCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã đầu sách không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Copies < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        // Yêu cầu 5: Sinh mã phiếu mới và tạo JSON
        string ticketId = $"PT-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
        var payload = new
        {
            TicketId = ticketId,
            BookCode = request.BookCode.Trim(),
            Copies = request.Copies
        };
        string jsonMessage = JsonSerializer.Serialize(payload);
        byte[] body = Encoding.UTF8.GetBytes(jsonMessage);

        // Yêu cầu 6: Khai báo hàng đợi library.transfers và gửi qua default exchange (RabbitMQ 7.x)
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

        _logger.LogInformation("Đã gửi phiếu {TicketId} cho sách {BookCode} ({Copies} bản).",
            ticketId, payload.BookCode, payload.Copies);

        return new TransferBooksReply { TicketId = ticketId };
    }
}