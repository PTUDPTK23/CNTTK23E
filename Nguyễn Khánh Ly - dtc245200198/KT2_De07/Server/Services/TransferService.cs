using Grpc.Core;
using Server.Models;
using Test02Starter.Grpc;

namespace Server.Services;

/// <summary>
/// Dịch vụ gRPC xử lý yêu cầu điều chuyển sách.
/// </summary>
public sealed class TransferService : Transfer.TransferBase
{
    private readonly RabbitMqPublisher _publisher;
    private readonly ILogger<TransferService> _logger;

    public TransferService(RabbitMqPublisher publisher, ILogger<TransferService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        var normalizedBookId = (request.BookId ?? string.Empty)
            .Replace("\uFEFF", string.Empty)
            .Trim();

        if (string.IsNullOrWhiteSpace(normalizedBookId))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã đầu sách (bookId) không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bản sách (quantity) phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = Guid.NewGuid().ToString();

        var transferMessage = new TransferMessage
        {
            TicketId = ticketId,
            BookId = normalizedBookId,
            Quantity = request.Quantity
        };

        try
        {
            await _publisher.PublishTransferAsync(transferMessage, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Yêu cầu điều chuyển sách bị hủy hoặc quá hạn (TicketId: {TicketId}, BookId: {BookId}).",
                ticketId,
                normalizedBookId);

            throw new RpcException(new Status(
                StatusCode.DeadlineExceeded,
                "Yêu cầu bị hủy hoặc hết thời gian chờ khi gửi thông điệp tới RabbitMQ."));
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Không thể gửi thông điệp điều chuyển sách tới RabbitMQ (TicketId: {TicketId}, BookId: {BookId}).",
                ticketId,
                normalizedBookId);

            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Không thể gửi thông điệp tới RabbitMQ: {ex.Message}"));
        }

        _logger.LogInformation(
            "Đã tạo phiếu điều chuyển sách: TicketId={TicketId}, BookId={BookId}, Quantity={Quantity}",
            ticketId,
            normalizedBookId,
            request.Quantity);

        return new TransferBooksReply
        {
            TicketId = ticketId
        };
    }
}
