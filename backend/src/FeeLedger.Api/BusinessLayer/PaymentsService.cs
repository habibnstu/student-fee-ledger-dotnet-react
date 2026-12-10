using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using FeeLedger.Api.Infrastructure;
using FeeLedger.Api.Models;
using Npgsql;

namespace FeeLedger.Api.BusinessLayer;

public class PaymentsService
{
    private readonly NpgsqlDataSource db;

    public PaymentsService(NpgsqlDataSource db)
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

    public async Task<PaymentOutcome> Create(Guid studentId, CreatePaymentRequest? req, string? idempotencyKey)
    {
        // ---- input যাচাই (DB ছোঁয়ার আগে) ----
        var key = (idempotencyKey ?? "").Trim();
        if (key.Length == 0)
            throw AppException.BadRequest("IDEMPOTENCY_KEY_REQUIRED", "The Idempotency-Key header is missing.");
        if (key.Length > 100)
            throw AppException.BadRequest("IDEMPOTENCY_KEY_INVALID", "The Idempotency-Key cannot be longer than 100 characters.");

        if (req?.Amount is not { } amount || amount <= 0)
            throw AppException.BadRequest("AMOUNT_INVALID", "The amount must be a whole number greater than 0.");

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
            ?? throw AppException.NotFound("STUDENT_NOT_FOUND", "Student not found.");

        var branchId = req.BranchId ?? student.BranchId;

        // ---- ২. একই Idempotency-Key আগে ব্যবহার হয়ে থাকলে নতুন payment নয় ----
        var existing = await conn.QuerySingleOrDefaultAsync<PaymentDto>(
            PaymentSelect + " WHERE p.IdempotencyKey = @key", new { key }, tx);
        if (existing is not null)
        {
            if (existing.StudentId != studentId || existing.Amount != amount || existing.BranchId != branchId)
                throw AppException.Conflict("IDEMPOTENCY_KEY_REUSED",
                    "This request key was already used for a different payment. Reload the page and try again.");

            // একই অনুরোধ আবার এসেছে (double-click বা retry): আগের payment-ই ফেরত, নতুন কিছু তৈরি হয় না
            var paidNow = await conn.ExecuteScalarAsync<int>(
                $"SELECT {StudentSql.PaidAmount("@studentId")}", new { studentId }, tx);
            return new PaymentOutcome(ToResult(existing, paidNow, student.TotalPayable), Replayed: true);
        }

        // ---- ৩. due হিসাব। বেশি হলে 422, এখনো counter ছোঁয়া হয়নি তাই কোনো receipt নম্বর খরচ হয়নি ----
        var paid = await conn.ExecuteScalarAsync<int>(
            $"SELECT {StudentSql.PaidAmount("@studentId")}", new { studentId }, tx);
        var due = student.TotalPayable - paid;
        if (due <= 0)
            throw AppException.Unprocessable("NO_DUE", "This student has no due, so no more payment can be taken.");
        if (amount > due)
            throw AppException.Unprocessable("AMOUNT_EXCEEDS_DUE",
                $"You cannot take more than the due. The current due is {due} BDT, but you entered {amount} BDT.");

        var branch = await conn.QuerySingleOrDefaultAsync<BranchRow>(
            "SELECT BranchNo, Name FROM tblBranch WHERE BranchId = @branchId", new { branchId }, tx)
            ?? throw AppException.NotFound("BRANCH_NOT_FOUND", "Branch not found.");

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
            throw AppException.Unprocessable("RECEIPT_LIMIT", "This branch has run out of receipt numbers (maximum 9,999,999).");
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
                "This request key was already used for a different payment. Reload the page and try again.");
        }

        var created = await conn.QuerySingleAsync<PaymentDto>(
            PaymentSelect + " WHERE p.IdempotencyKey = @key", new { key }, tx);
        await tx.CommitAsync();

        return new PaymentOutcome(ToResult(created, paid + amount, student.TotalPayable), Replayed: false);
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
        const string badFormat = "The payment time could not be understood. Give both date and time, e.g. 2026-12-10T14:30.";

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
            throw AppException.BadRequest("RECEIVED_AT_FUTURE", "The payment time cannot be in the future.");
        return parsed;
    }
}

