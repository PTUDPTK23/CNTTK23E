using Grpc.Core;
using Library.BookTransfer;
using RabbitMQ.Client.Exceptions;
using Server.Models;

namespace Server.Services;

public sealed class BookTransferGrpcService : BookTransferService.BookTransferServiceBase
{
    private readonly RabbitMqTransferPublisher _publisher;
    private readonly ILogger<BookTransferGrpcService> _logger;

    public BookTransferGrpcService(
        RabbitMqTransferPublisher publisher,
        ILogger<BookTransferGrpcService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookId))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã đầu sách không được trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bản sách phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = Guid.NewGuid().ToString();
        var bookId = request.BookId.Trim();
        var message = new BookTransferMessage(ticketId, bookId, request.Quantity);

        try
        {
            await _publisher.PublishAsync(message, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(
                StatusCode.DeadlineExceeded,
                "Yêu cầu bị hủy hoặc vượt quá thời hạn khi gửi phiếu tới RabbitMQ."));
        }
        catch (BrokerUnreachableException ex)
        {
            _logger.LogError(ex, "Không thể kết nối RabbitMQ khi gửi phiếu {TicketId}.", ticketId);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                "Không thể kết nối tới RabbitMQ để gửi phiếu điều chuyển."));
        }

        _logger.LogInformation(
            "Đã tạo và gửi phiếu điều chuyển {TicketId} (Mã đầu sách: {BookId}, Số bản sách: {Quantity}).",
            ticketId,
            bookId,
            request.Quantity);

        return new TransferBooksReply
        {
            TicketId = ticketId
        };
    }
}
