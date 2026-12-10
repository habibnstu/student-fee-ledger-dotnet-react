namespace FeeLedger.Api.Models;

public class PaymentDto
{
    public Guid PaymentId { get; set; }
    public Guid StudentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public string ReceiptNo { get; set; } = "";
    public int Amount { get; set; }
    public DateTime ReceivedAt { get; set; }
    // reverse হয়ে থাকলে কবে ও কেন; নইলে null। reverse হওয়া payment জমার হিসাবে গোনা হয় না।
    public DateTime? ReversedAt { get; set; }
    public string? ReversalReason { get; set; }
}

/// <summary>payment তৈরির উত্তর: payment-এর তথ্য + student-এর নতুন মোট জমা ও due।</summary>
public class PaymentResultDto : PaymentDto
{
    public int TotalPaid { get; set; }
    public int Due { get; set; }
}

// receivedAt একটা লেখা (ISO-8601), কারণ timezone ছাড়া এলে সেটা বাংলাদেশ সময় ধরতে হবে — server-এর timezone নয়
public record CreatePaymentRequest(int? Amount, string? ReceivedAt, Guid? BranchId);

internal class StudentLockRow
{
    public Guid StudentId { get; set; }
    public Guid BranchId { get; set; }
    public int TotalPayable { get; set; }
}

internal class BranchRow
{
    public int BranchNo { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>payment তৈরির ফল। Replayed = একই Idempotency-Key-তে আগের payment-ই ফেরত এসেছে।</summary>
public record PaymentOutcome(PaymentResultDto Result, bool Replayed);
