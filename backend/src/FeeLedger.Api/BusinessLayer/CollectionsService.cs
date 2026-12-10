using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using FeeLedger.Api.Infrastructure;
using FeeLedger.Api.Models;
using Npgsql;

namespace FeeLedger.Api.BusinessLayer;

public class CollectionsService
{
    private readonly NpgsqlDataSource db;

    public CollectionsService(NpgsqlDataSource db)
    {
        this.db = db;
    }

    // "দিন" = বাংলাদেশের দিন (UTC+6, কোনো daylight saving নেই), server যে timezone-এই চলুক।
    private static readonly TimeSpan Dhaka = TimeSpan.FromHours(6);
    private const int ListLimit = 1000;

    public async Task<CollectionReportDto> Get(Guid branchId, string? date)
    {
        if (string.IsNullOrWhiteSpace(date)
            || !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || day.Year < 2000 || day.Year > 2100)
            throw AppException.BadRequest("INVALID_DATE", "তারিখ YYYY-MM-DD রূপে দিন (যেমন 2026-12-10)।");

        // [দিনের ০০:০০, পরের দিনের ০০:০০) বাংলাদেশ সময়, UTC-তে রূপান্তর। server-এর local timezone কোথাও ব্যবহার হয়নি।
        var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Dhaka).UtcDateTime;
        var end = new DateTimeOffset(day.AddDays(1).ToDateTime(TimeOnly.MinValue), Dhaka).UtcDateTime;

        await using var conn = await db.OpenConnectionAsync();
        // একই snapshot, যাতে সংখ্যা ও তালিকা মিলে যায় (মাঝখানে নতুন payment ঢুকলেও)
        await using var tx = await conn.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);

        var branch = await conn.QuerySingleOrDefaultAsync<(Guid BranchId, int BranchNo, string Name)?>(
            "SELECT BranchId, BranchNo, Name FROM tblBranch WHERE BranchId = @branchId", new { branchId }, tx)
            ?? throw AppException.NotFound("BRANCH_NOT_FOUND", "এই branch পাওয়া যায়নি।");

        var args = new { branchId, start, end, limit = ListLimit };

        // Payment: ReceivedAt-এর দিনে। পরে reverse হলেও এই দিনের সংখ্যা বদলায় না।
        var pay = await conn.QuerySingleAsync<Totals>(
            @"SELECT count(*)::int AS Cnt, COALESCE(SUM(Amount), 0)::bigint AS Total
              FROM tblPayment WHERE BranchId = @branchId AND ReceivedAt >= @start AND ReceivedAt < @end", args, tx);

        // Reversal: ReversedAt-এর দিনে, মূল payment-এর branch-এ (payment যে branch-এ নেওয়া)।
        var rev = await conn.QuerySingleAsync<Totals>(
            @"SELECT count(*)::int AS Cnt, COALESCE(SUM(p.Amount), 0)::bigint AS Total
              FROM tblPaymentReversal r JOIN tblPayment p ON p.PaymentId = r.PaymentId
              WHERE p.BranchId = @branchId AND r.ReversedAt >= @start AND r.ReversedAt < @end", args, tx);

        var payments = (await conn.QueryAsync<CollectionPaymentRow>(
            @"SELECT p.PaymentId, p.StudentId, s.Name AS StudentName, p.ReceiptNo, p.Amount, p.ReceivedAt
              FROM tblPayment p JOIN tblStudent s ON s.StudentId = p.StudentId
              WHERE p.BranchId = @branchId AND p.ReceivedAt >= @start AND p.ReceivedAt < @end
              ORDER BY p.ReceivedAt, p.ReceiptSeq LIMIT @limit", args, tx)).ToList();

        var reversals = (await conn.QueryAsync<CollectionReversalRow>(
            @"SELECT p.PaymentId, p.StudentId, s.Name AS StudentName, p.ReceiptNo, p.Amount, r.Reason, r.ReversedAt
              FROM tblPaymentReversal r
              JOIN tblPayment p ON p.PaymentId = r.PaymentId
              JOIN tblStudent s ON s.StudentId = p.StudentId
              WHERE p.BranchId = @branchId AND r.ReversedAt >= @start AND r.ReversedAt < @end
              ORDER BY r.ReversedAt LIMIT @limit", args, tx)).ToList();

        await tx.CommitAsync();

        return new CollectionReportDto
        {
            Date = date,
            BranchId = branch.BranchId,
            BranchNo = branch.BranchNo,
            BranchName = branch.Name,
            PeriodStart = start,
            PeriodEnd = end,
            PaymentCount = pay.Cnt,
            PaymentTotal = pay.Total,
            ReversalCount = rev.Cnt,
            ReversalTotal = rev.Total,
            NetTotal = pay.Total - rev.Total,
            ListsTruncated = pay.Cnt > ListLimit || rev.Cnt > ListLimit,
            Payments = payments,
            Reversals = reversals,
        };
    }

    private class Totals
    {
        public int Cnt { get; set; }
        public long Total { get; set; }
    }
}
