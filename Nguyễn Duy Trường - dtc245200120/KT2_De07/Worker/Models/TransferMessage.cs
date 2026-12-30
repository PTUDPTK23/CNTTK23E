namespace Worker.Models;

public sealed class TransferMessage
{
    public string TransferId { get; set; } = string.Empty;
    public string BookCode { get; set; } = string.Empty;
    public int Copies { get; set; }
}
