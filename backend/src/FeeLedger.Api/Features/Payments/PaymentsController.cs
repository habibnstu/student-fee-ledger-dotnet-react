using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using FeeLedger.Api.Features.Students;
using FeeLedger.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Npgsql;

namespace FeeLedger.Api.Features.Payments;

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

[Route("students/{studentId:guid}/payments")]
public class PaymentsController : ControllerBase
{
    private readonly NpgsqlDataSource db;

    public PaymentsController(NpgsqlDataSource db)
    {
        this.db = db;
    }

    public static readonly TimeSpan Dhaka = TimeSpan.FromHours(6);
    private static readonly Regex HasOffset = new(@"(Z|z|[+-]\d{2}(:?\d{2})?)$", RegexOptions.Compiled);

    private const string PaymentSelect =
        @"SELECT p.PaymentId, p.StudentId, p.BranchId, b.Name AS BranchName, p.ReceiptNo, p.Amount, p.ReceivedAt,
                 r.ReversedAt, r.Reason AS ReversalReason
          FROM tblPayment p
          JOIN tblBranch b ON b.BranchId = p.BranchId
          LEFT JOIN tblPaymentReversal r ON r.PaymentId = p.PaymentId";

    [HttpPost]
    public async Task<IActionResult> Create(
        Guid studentId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreatePaymentRequest? req)
    {
        // ---- input যাচাই (DB ছোঁয়ার আগে) ----
        var key = Request.Headers["Idempotency-Key"].ToString().Trim();
        if (key.Length == 0)
            throw AppException.BadRequest("IDEMPOTENCY_KEY_REQUIRED", "Idempotency-Key header দেওয়া হয়নি।");
        if (key.Length > 100)
            throw AppException.BadRequest("IDEMPOTENCY_KEY_INVALID", "Idempotency-Key ১০০ অক্ষরের বেশি হতে পারবে না।");

        if (req?.Amount is not { } amount || amount <= 0)
            throw AppException.BadRequest("AMOUNT_INVALID", "টাকার অঙ্ক ০-র বেশি একটা পূর্ণ সংখ্যা হতে হবে।");

        var now = DateTimeOffset.UtcNow;
        var receivedAt = ParseReceivedAt(req.ReceivedAt, now) ?? now;

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        // কোনো আটকে থাকা transaction যেন সবাইকে চিরকাল আটকে না রাখে: lock ১০ সেকেন্ডে না পেলে 55P03 → 503
        await conn.ExecuteAsync("SET LOCAL lock_timeout = '10s'", transaction: tx);

        // ---- ১. আগে student row lock। payment ও reversal-এ lock-এর ক্রম সবখানে: student, তারপর branch counter ----
        var student = await conn.QuerySingleOrDefaultAsync<StudentLockRow>(
            "SELECT StudentId, BranchId, TotalPayable FROM tblStudent WHERE StudentId = @studentId FOR UPDATE",
            new { studentId }, tx)
            ?? throw AppException.NotFound("STUDENT_NOT_FOUND", "এই student পাওয়া যায়নি।");

        var branchId = req.BranchId ?? student.BranchId;

        // ---- ২. একই Idempotency-Key আগে ব্যবহার হয়ে থাকলে নতুন payment নয় ----
        var existing = await conn.QuerySingleOrDefaultAsync<PaymentDto>(
            PaymentSelect + " WHERE p.IdempotencyKey = @key", new { key }, tx);
        if (existing is not null)
        {
            if (existing.StudentId != studentId || existing.Amount != amount || existing.BranchId != branchId)
                throw AppException.Conflict("IDEMPOTENCY_KEY_REUSED",
                    "এই অনুরোধের নম্বর আগে অন্য একটা payment-এ ব্যবহার হয়ে গেছে। পাতাটি reload করে আবার চেষ্টা করুন।");

            // একই অনুরোধ আবার এসেছে (double-click বা retry): আগের payment-ই ফেরত, নতুন কিছু তৈরি হয় না
            var paidNow = await conn.ExecuteScalarAsync<int>(
                $"SELECT {StudentSql.PaidAmount("@studentId")}", new { studentId }, tx);
            Response.Headers["Idempotent-Replayed"] = "true";
            return Ok(ToResult(existing, paidNow, student.TotalPayable));
        }

        // ---- ৩. due হিসাব। বেশি হলে 422, এখনো counter ছোঁয়া হয়নি তাই কোনো receipt নম্বর খরচ হয়নি ----
        var paid = await conn.ExecuteScalarAsync<int>(
            $"SELECT {StudentSql.PaidAmount("@studentId")}", new { studentId }, tx);
        var due = student.TotalPayable - paid;
        if (due <= 0)
            throw AppException.Unprocessable("NO_DUE", "এই student-এর কোনো due নেই, তাই আর টাকা নেওয়া যাবে না।");
        if (amount > due)
            throw AppException.Unprocessable("AMOUNT_EXCEEDS_DUE",
                $"due-এর বেশি টাকা নেওয়া যাবে না। এখন due আছে {due} টাকা, আপনি {amount} টাকা দিয়েছেন।");

        var branch = await conn.QuerySingleOrDefaultAsync<BranchRow>(
            "SELECT BranchNo, Name FROM tblBranch WHERE BranchId = @branchId", new { branchId }, tx)
            ?? throw AppException.NotFound("BRANCH_NOT_FOUND", "এই branch পাওয়া যায়নি।");

        // ---- ৪. receipt নম্বর: counter বাড়ানো একই transaction-এ। rollback হলে নম্বরও ফেরত যায়, তাই gap হয় না ----
        int seq;
        try
        {
            seq = await conn.ExecuteScalarAsync<int?>(
                @"UPDATE tblBranchReceiptCounter SET LastSeq = LastSeq + 1
                  WHERE BranchId = @branchId RETURNING LastSeq", new { branchId }, tx)
                ?? throw new InvalidOperationException("Branch-এর receipt counter পাওয়া যায়নি।");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation)
        {
            throw AppException.Unprocessable("RECEIPT_LIMIT", "এই branch-এর receipt নম্বর শেষ হয়ে গেছে (সর্বোচ্চ ৯৯,৯৯,৯৯৯টি)।");
        }
        var receiptNo = (branch.BranchNo * 10_000_000L + seq).ToString("D10", CultureInfo.InvariantCulture);

        try
        {
            await conn.ExecuteAsync(
                @"INSERT INTO tblPayment (StudentId, BranchId, Amount, ReceivedAt, ReceiptSeq, ReceiptNo, IdempotencyKey)
                  VALUES (@studentId, @branchId, @amount, @receivedAt, @seq, @receiptNo, @key)",
                new { studentId, branchId, amount, receivedAt = receivedAt.UtcDateTime, seq, receiptNo, key }, tx);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation
            && string.Equals(ex.ConstraintName, "UQ_tblPayment_IdempotencyKey", StringComparison.OrdinalIgnoreCase))
        {
            // অন্য student-এর জন্য একই key একই মুহূর্তে এসেছিল
            throw AppException.Conflict("IDEMPOTENCY_KEY_REUSED",
                "এই অনুরোধের নম্বর আগে অন্য একটা payment-এ ব্যবহার হয়ে গেছে। পাতাটি reload করে আবার চেষ্টা করুন।");
        }

        var created = await conn.QuerySingleAsync<PaymentDto>(
            PaymentSelect + " WHERE p.IdempotencyKey = @key", new { key }, tx);
        await tx.CommitAsync();

        return Created($"/students/{studentId}", ToResult(created, paid + amount, student.TotalPayable));
    }

    private static PaymentResultDto ToResult(PaymentDto p, int totalPaid, int totalPayable) => new()
    {
        PaymentId = p.PaymentId,
        StudentId = p.StudentId,
        BranchId = p.BranchId,
        BranchName = p.BranchName,
        ReceiptNo = p.ReceiptNo,
        Amount = p.Amount,
        ReceivedAt = p.ReceivedAt,
        ReversedAt = p.ReversedAt,
        ReversalReason = p.ReversalReason,
        TotalPaid = totalPaid,
        Due = totalPayable - totalPaid,
    };

    /// <summary>
    /// receivedAt পার্স করে। +06:00 বা Z থাকলে সেটাই; কিছু না থাকলে বাংলাদেশ সময় (server-এর timezone নয়)।
    /// ভবিষ্যতের হলে বা ভুল হলে 400। খালি হলে null (মানে "এখনই")।
    /// </summary>
    private static readonly Regex IsoDateTime = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d{1,7})?)?(Z|[+-]\d{2}:\d{2})?$", RegexOptions.Compiled);

    public static DateTimeOffset? ParseReceivedAt(string? raw, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim();
        const string badFormat = "টাকা নেওয়ার সময় বোঝা যায়নি। তারিখ ও সময় দুটোই দিন, যেমন 2026-12-10T14:30।";

        DateTimeOffset parsed;
        // শুধু ISO 8601 (2026-12-10T14:30[:ss[.fff]][Z|+06:00])। সময়হীন তারিখ (দিনের কোন সময় ধরব?) আর 12/08/2026-এর মতো
        // অস্পষ্ট রূপ (মাস/দিন নাকি দিন/মাস?) নিলে নিঃশব্দে ভুল দিনে টাকা বসে যেতে পারে, তাই গ্রহণ করি না।
        if (!IsoDateTime.IsMatch(s))
            throw AppException.BadRequest("RECEIVED_AT_INVALID", badFormat);

        if (HasOffset.IsMatch(s))
        {
            if (!DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                throw AppException.BadRequest("RECEIVED_AT_INVALID", badFormat);
        }
        else
        {
            if (!DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
                throw AppException.BadRequest("RECEIVED_AT_INVALID", badFormat);
            parsed = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Dhaka);
        }

        if (parsed.Year < 2000)
            throw AppException.BadRequest("RECEIVED_AT_INVALID", badFormat);
        if (parsed > now)
            throw AppException.BadRequest("RECEIVED_AT_FUTURE", "টাকা নেওয়ার সময় ভবিষ্যতের হতে পারবে না।");
        return parsed;
    }
}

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
