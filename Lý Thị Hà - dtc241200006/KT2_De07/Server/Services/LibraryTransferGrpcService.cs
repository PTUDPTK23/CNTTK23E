using Grpc.Core;
using LibraryTransfer.Contracts;
using RabbitMQ.Client.Exceptions;
using Server.Messaging;
using Server.Models;

namespace Server.Services;

public sealed class LibraryTransferGrpcService(
    RabbitMqTransferPublisher publisher,
    ILogger<LibraryTransferGrpcService> logger) : LibraryTransferService.LibraryTransferServiceBase
{
    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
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

        var ticketId = $"TRF-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var bookCode = request.BookCode.Trim();
        var message = new TransferTicketMessage(
            TicketId: ticketId,
            BookCode: bookCode,
            Copies: request.Copies);

        try
        {
            await publisher.PublishAsync(message, context.CancellationToken);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Yêu cầu điều chuyển {TicketId} đã bị hủy hoặc hết hạn.", ticketId);
            throw new RpcException(new Status(
                StatusCode.Cancelled,
                "Yêu cầu đã bị hủy trước khi gửi phiếu vào hàng đợi."));
        }
        catch (BrokerUnreachableException ex)
        {
            logger.LogError(ex, "Không thể kết nối tới RabbitMQ cho phiếu {TicketId}.", ticketId);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                "Không thể kết nối tới RabbitMQ trên localhost."));
        }
        catch (OperationInterruptedException ex)
        {
            logger.LogError(ex, "Lỗi thao tác hàng đợi RabbitMQ cho phiếu {TicketId}.", ticketId);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Lỗi hàng đợi RabbitMQ: {ex.Message}"));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi nội bộ khi gửi phiếu {TicketId}.", ticketId);
            throw new RpcException(new Status(
                StatusCode.Internal,
                "Đã xảy ra lỗi nội bộ khi gửi phiếu điều chuyển sách."));
        }

        logger.LogInformation(
            "[Server] Đã gửi phiếu {TicketId} vào hàng đợi '{Queue}' | Mã đầu sách: {BookCode} | Số bản: {Copies}",
            ticketId,
            RabbitMqTransferPublisher.QueueName,
            bookCode,
            request.Copies);

        return new TransferBooksReply
        {
            TicketId = ticketId
        };
    }
}
