namespace LibraryTransfers;

public sealed record TransferMessage(string TransferId, string BookCode, int Copies)
{
    public const string QueueName = "library.transfers";
}
