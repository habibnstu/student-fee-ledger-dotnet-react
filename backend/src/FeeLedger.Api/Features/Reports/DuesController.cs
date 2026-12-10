using Dapper;
using FeeLedger.Api.Features.Students;
using FeeLedger.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Npgsql;

namespace FeeLedger.Api.Features.Reports;

public class DueStudentRow
{
    public Guid StudentId { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public int TotalPayable { get; set; }
    public int TotalPaid { get; set; }
    public int Due { get; set; }
}

public class DueProgramGroup
{
    public Guid ProgramId { get; set; }
    public string ProgramName { get; set; } = "";
    /// <summary>এই program-এ কতজনের due আছে (তালিকা ছোট করা হলেও এই সংখ্যা সবার)।</summary>
    public int StudentCount { get; set; }
    public long TotalPayable { get; set; }
    public long TotalPaid { get; set; }
    public long TotalDue { get; set; }
    public bool Truncated { get; set; }
    public List<DueStudentRow> Students { get; set; } = new();
}

public class DueReportDto
{
    public Guid BranchId { get; set; }
    public int BranchNo { get; set; }
    public string BranchName { get; set; } = "";
    public int StudentCount { get; set; }
    public long TotalPayable { get; set; }
    public long TotalPaid { get; set; }
    public long TotalDue { get; set; }
    public List<DueProgramGroup> Programs { get; set; } = new();
}

[Route("branches/{branchId:guid}/dues")]
public class DuesController : ControllerBase
{
    private readonly NpgsqlDataSource db;

    public DuesController(NpgsqlDataSource db)
    {
        this.db = db;
    }

    // প্রতি program-এ সবচেয়ে বেশি due-র এতজন দেখাই; যোগফল ও সংখ্যা সবসময় সবার
    private const int PerProgramLimit = 200;

    private class Row
    {
        public Guid ProgramId { get; set; }
        public string ProgramName { get; set; } = "";
        public Guid StudentId { get; set; }
        public string Name { get; set; } = "";
        public string Mobile { get; set; } = "";
        public int TotalPayable { get; set; }
        public int TotalPaid { get; set; }
        public int Due { get; set; }
        public long ProgCount { get; set; }
        public long ProgPayable { get; set; }
        public long ProgPaid { get; set; }
        public long ProgDue { get; set; }
    }

    /// <summary>
    /// Branch-এর due report, program অনুযায়ী ভাগ করে। "Branch-এর student" = যে branch-এ ভর্তি হয়েছে।
    /// শুধু যাদের due &gt; 0। due কোথাও জমা থাকে না: প্রতিবার totalPayable − (reverse না হওয়া payment) থেকে বের হয়।
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Get(Guid branchId)
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);

        var branch = await conn.QuerySingleOrDefaultAsync<(Guid BranchId, int BranchNo, string Name)?>(
            "SELECT BranchId, BranchNo, Name FROM tblBranch WHERE BranchId = @branchId", new { branchId }, tx)
            ?? throw AppException.NotFound("BRANCH_NOT_FOUND", "এই branch পাওয়া যায়নি।");

        // window function: প্রতি row-এ তার program-এর যোগফল ও ক্রম; তাই সংখ্যা সবার, কিন্তু তালিকা ছোট
        var rows = (await conn.QueryAsync<Row>($@"
            SELECT * FROM (
              SELECT d.ProgramId, pr.Name AS ProgramName, d.StudentId, d.Name, d.Mobile, d.TotalPayable, d.TotalPaid, d.Due,
                     count(*)        OVER w AS ProgCount,
                     sum(d.TotalPayable) OVER w AS ProgPayable,
                     sum(d.TotalPaid)    OVER w AS ProgPaid,
                     sum(d.Due)          OVER w AS ProgDue,
                     row_number() OVER (PARTITION BY d.ProgramId ORDER BY d.Due DESC, d.Name, d.StudentId) AS Rn
              FROM (
                SELECT s.StudentId, s.Name, s.Mobile, s.ProgramId, s.TotalPayable,
                       {StudentSql.PaidAmount("s.StudentId")} AS TotalPaid,
                       s.TotalPayable - {StudentSql.PaidAmount("s.StudentId")} AS Due
                FROM tblStudent s WHERE s.BranchId = @branchId
              ) d
              JOIN tblProgram pr ON pr.ProgramId = d.ProgramId
              WHERE d.Due > 0
              WINDOW w AS (PARTITION BY d.ProgramId)
            ) x
            WHERE x.Rn <= @limit
            ORDER BY x.ProgramName, x.Rn",
            new { branchId, limit = PerProgramLimit }, tx)).ToList();

        await tx.CommitAsync();

        var report = new DueReportDto { BranchId = branch.BranchId, BranchNo = branch.BranchNo, BranchName = branch.Name };
        foreach (var g in rows.GroupBy(r => r.ProgramId))
        {
            var first = g.First();
            report.Programs.Add(new DueProgramGroup
            {
                ProgramId = g.Key,
                ProgramName = first.ProgramName,
                StudentCount = (int)first.ProgCount,
                TotalPayable = first.ProgPayable,
                TotalPaid = first.ProgPaid,
                TotalDue = first.ProgDue,
                Truncated = first.ProgCount > g.Count(),
                Students = g.Select(r => new DueStudentRow
                {
                    StudentId = r.StudentId, Name = r.Name, Mobile = r.Mobile,
                    TotalPayable = r.TotalPayable, TotalPaid = r.TotalPaid, Due = r.Due,
                }).ToList(),
            });
        }
        report.StudentCount = report.Programs.Sum(p => p.StudentCount);
        report.TotalPayable = report.Programs.Sum(p => p.TotalPayable);
        report.TotalPaid = report.Programs.Sum(p => p.TotalPaid);
        report.TotalDue = report.Programs.Sum(p => p.TotalDue);
        return Ok(report);
    }
}
