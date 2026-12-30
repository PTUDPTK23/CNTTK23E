using BookTransfer.Contracts;
using Grpc.Core;
using Grpc.Net.Client;

if (args.Length < 2)
{
    Console.WriteLine("Usage: Client <bookCode> <quantity>");
    return;
}

if (!int.TryParse(args[1], out var quantity))
{
    Console.WriteLine("Invalid data: quantity must be an integer.");
    return;
}

try
{
    using var channel = GrpcChannel.ForAddress("http://localhost:5001");
    var client = new BookTransfer.Contracts.BookTransfer.BookTransferClient(channel);
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest
        {
            BookCode = args[0],
            Quantity = quantity
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Ticket ID: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Deadline exceeded: the server did not respond within 3 seconds.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Invalid data: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"gRPC error ({ex.StatusCode}): {ex.Status.Detail}");
}
