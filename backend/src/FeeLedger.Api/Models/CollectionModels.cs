namespace FeeLedger.Api.Models;

public class CollectionPaymentRow
{
    public Guid PaymentId { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = "";
    public string ReceiptNo { get; set; } = "";
    public int Amount { get; set; }
    public DateTime ReceivedAt { get; set; }
}

public class CollectionReversalRow
{
    public Guid PaymentId { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = "";
    public string ReceiptNo { get; set; } = "";
    public int Amount { get; set; }
    public string Reason { get; set; } = "";
    public DateTime ReversedAt { get; set; }
}

public class CollectionReportDto
{
    public string Date { get; set; } = "";
    public Guid BranchId { get; set; }
    public int BranchNo { get; set; }
    public string BranchName { get; set; } = "";
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public int PaymentCount { get; set; }
    public long PaymentTotal { get; set; }
    public int ReversalCount { get; set; }
    public long ReversalTotal { get; set; }
    public long NetTotal { get; set; }
    public bool ListsTruncated { get; set; }
    public List<CollectionPaymentRow> Payments { get; set; } = new();
    public List<CollectionReversalRow> Reversals { get; set; } = new();
}
