namespace FeeLedger.Api.Models;

public record ReversePaymentRequest(string? Reason);

public class ReversalResultDto
{
    public Guid PaymentId { get; set; }
    public Guid StudentId { get; set; }
    public string ReceiptNo { get; set; } = "";
    public int Amount { get; set; }
    public string Reason { get; set; } = "";
    public DateTime ReversedAt { get; set; }
    public int TotalPaid { get; set; }
    public int Due { get; set; }
}
