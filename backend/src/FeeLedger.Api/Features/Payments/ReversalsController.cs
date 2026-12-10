using Dapper;
using FeeLedger.Api.Features.Students;
using FeeLedger.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Npgsql;

namespace FeeLedger.Api.Features.Payments;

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

[Route("payments/{paymentId:guid}/reversal")]
public class ReversalsController : ControllerBase
{
    private readonly NpgsqlDataSource db;

    public ReversalsController(NpgsqlDataSource db)
    {
        this.db = db;
    }

    private const int MaxReasonLength = 500;

    [HttpPost]
    public async Task<IActionResult> Reverse(Guid paymentId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReversePaymentRequest? req)
    {
        var reason = req?.Reason?.Trim();
        if (string.IsNullOrEmpty(reason))
            throw AppException.BadRequest("REASON_REQUIRED", "Reverse করার কারণ লিখুন।");
        if (reason.Length > MaxReasonLength)
            throw AppException.BadRequest("REASON_TOO_LONG", $"কারণ {MaxReasonLength} অক্ষরের বেশি হতে পারবে না।");

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        await conn.ExecuteAsync("SET LOCAL lock_timeout = '10s'", transaction: tx);

        // ---- ১. payment কোন student-এর, সেটা আগে জেনে নিই (এখনো কোনো lock নয়) ----
        var studentId = await conn.QuerySingleOrDefaultAsync<Guid?>(
            "SELECT StudentId FROM tblPayment WHERE PaymentId = @paymentId", new { paymentId }, tx)
            ?? throw AppException.NotFound("PAYMENT_NOT_FOUND", "এই payment পাওয়া যায়নি।");

        // ---- ২. student row lock। payment-এর মতো একই ক্রম: আগে student, তারপর (লাগলে) branch counter।
        //         reversal-এ counter লাগে না, কারণ reversal-এর আলাদা receipt নম্বর নেই। ----
        var student = await conn.QuerySingleAsync<StudentLockRow>(
            "SELECT StudentId, BranchId, TotalPayable FROM tblStudent WHERE StudentId = @studentId FOR UPDATE",
            new { studentId }, tx);

        // ---- ৩. lock পাওয়ার পর নতুন করে দেখি: অন্য কেউ এর মধ্যে reverse করে ফেলেনি তো ----
        var payment = await conn.QuerySingleAsync<(string ReceiptNo, int Amount)>(
            "SELECT ReceiptNo, Amount FROM tblPayment WHERE PaymentId = @paymentId", new { paymentId }, tx);

        var already = await conn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM tblPaymentReversal WHERE PaymentId = @paymentId)", new { paymentId }, tx);
        if (already) throw AlreadyReversed();

        DateTime reversedAt;
        try
        {
            reversedAt = await conn.QuerySingleAsync<DateTime>(
                @"INSERT INTO tblPaymentReversal (PaymentId, Reason, ReversedAt)
                  VALUES (@paymentId, @reason, @reversedAt) RETURNING ReversedAt",
                new { paymentId, reason, reversedAt = DateTimeOffset.UtcNow.UtcDateTime }, tx);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw AlreadyReversed(); // শেষ পাহারা: DB-র UNIQUE(PaymentId)
        }

        var paid = await conn.ExecuteScalarAsync<int>(
            $"SELECT {StudentSql.PaidAmount("@studentId")}", new { studentId }, tx);
        await tx.CommitAsync();

        return Created($"/students/{studentId}", new ReversalResultDto
        {
            PaymentId = paymentId,
            StudentId = studentId,
            ReceiptNo = payment.ReceiptNo,
            Amount = payment.Amount,
            Reason = reason,
            ReversedAt = reversedAt,
            TotalPaid = paid,
            Due = student.TotalPayable - paid,
        });
    }

    private static AppException AlreadyReversed() =>
        AppException.Conflict("ALREADY_REVERSED", "এই payment আগেই reverse করা হয়েছে। একটা payment শুধু একবারই reverse করা যায়।");
}
