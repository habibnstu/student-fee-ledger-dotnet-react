using Dapper;
using FeeLedger.Api.Models;
using Npgsql;

namespace FeeLedger.Api.BusinessLayer;

public class DashboardService
{
    private readonly NpgsqlDataSource db;

    public DashboardService(NpgsqlDataSource db)
    {
        this.db = db;
    }

    // "দিন" = বাংলাদেশের দিন (UTC+6, কোনো daylight saving নেই), server যে timezone-এই চলুক।
    private static readonly TimeSpan Dhaka = TimeSpan.FromHours(6);

    private class Totals
    {
        public int Cnt { get; set; }
        public long Total { get; set; }
    }

    /// <summary>
    /// সব branch মিলিয়ে সারসংক্ষেপ। কোনো সংখ্যা আলাদা করে জমা রাখা হয় না: due = totalPayable − (reverse না হওয়া payment),
    /// প্রতিবার database থেকে বের হয়। সব সংখ্যা একই snapshot-এ, যাতে যোগফল ও branch-তালিকা মিলে যায়।
    /// </summary>
    public async Task<DashboardDto> Get()
    {
        var nowDhaka = DateTimeOffset.UtcNow.ToOffset(Dhaka);
        var today = DateOnly.FromDateTime(nowDhaka.DateTime);
        var start = new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), Dhaka).UtcDateTime;
        var end = new DateTimeOffset(today.AddDays(1).ToDateTime(TimeOnly.MinValue), Dhaka).UtcDateTime;

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);

        var counts = await conn.QuerySingleAsync<(int Programs, int Courses)>(
            "SELECT (SELECT count(*) FROM tblProgram)::int, (SELECT count(*) FROM tblCourse)::int", transaction: tx);

        // প্রতি student-এর reverse না হওয়া জমা একবারই বের করে branch অনুযায়ী যোগ। student ছাড়া branch-ও আসে (LEFT JOIN)।
        var branches = (await conn.QueryAsync<DashboardBranchRow>(@"
            WITH paid AS (
              SELECT p.StudentId, SUM(p.Amount)::bigint AS Paid
              FROM tblPayment p
              WHERE NOT EXISTS (SELECT 1 FROM tblPaymentReversal r WHERE r.PaymentId = p.PaymentId)
              GROUP BY p.StudentId
            ), per AS (
              SELECT s.BranchId,
                     count(*)::int AS StudentCount,
                     count(*) FILTER (WHERE s.TotalPayable > COALESCE(paid.Paid, 0))::int AS StudentsWithDue,
                     SUM(s.TotalPayable)::bigint AS TotalPayable,
                     SUM(COALESCE(paid.Paid, 0))::bigint AS TotalPaid
              FROM tblStudent s LEFT JOIN paid ON paid.StudentId = s.StudentId
              GROUP BY s.BranchId
            )
            SELECT b.BranchId, b.BranchNo, b.Name,
                   COALESCE(per.StudentCount, 0) AS StudentCount,
                   COALESCE(per.StudentsWithDue, 0) AS StudentsWithDue,
                   COALESCE(per.TotalPayable, 0) AS TotalPayable,
                   COALESCE(per.TotalPaid, 0) AS TotalPaid,
                   COALESCE(per.TotalPayable, 0) - COALESCE(per.TotalPaid, 0) AS TotalDue
            FROM tblBranch b LEFT JOIN per ON per.BranchId = b.BranchId
            ORDER BY b.BranchNo", transaction: tx)).ToList();

        // আজকের collection: payment ReceivedAt-এর দিনে, reversal ReversedAt-এর দিনে (collection report-এর নিয়ম)
        var args = new { start, end };
        var pay = await conn.QuerySingleAsync<Totals>(
            @"SELECT count(*)::int AS Cnt, COALESCE(SUM(Amount), 0)::bigint AS Total
              FROM tblPayment WHERE ReceivedAt >= @start AND ReceivedAt < @end", args, tx);
        var rev = await conn.QuerySingleAsync<Totals>(
            @"SELECT count(*)::int AS Cnt, COALESCE(SUM(p.Amount), 0)::bigint AS Total
              FROM tblPaymentReversal r JOIN tblPayment p ON p.PaymentId = r.PaymentId
              WHERE r.ReversedAt >= @start AND r.ReversedAt < @end", args, tx);

        await tx.CommitAsync();

        return new DashboardDto
        {
            BranchCount = branches.Count,
            ProgramCount = counts.Programs,
            CourseCount = counts.Courses,
            StudentCount = branches.Sum(b => b.StudentCount),
            StudentsWithDue = branches.Sum(b => b.StudentsWithDue),
            TotalPayable = branches.Sum(b => b.TotalPayable),
            TotalPaid = branches.Sum(b => b.TotalPaid),
            TotalDue = branches.Sum(b => b.TotalDue),
            Today = today.ToString("yyyy-MM-dd"),
            TodayPaymentCount = pay.Cnt,
            TodayPaymentTotal = pay.Total,
            TodayReversalTotal = rev.Total,
            TodayNet = pay.Total - rev.Total,
            Branches = branches,
        };
    }
}
