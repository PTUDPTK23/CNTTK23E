namespace Library.Contracts;

// Cấu trúc dữ liệu được serialize thành JSON để gửi qua RabbitMQ.
public sealed record TransferMessage(
    string TransferId,
    string BookCode,
    int Quantity
);
