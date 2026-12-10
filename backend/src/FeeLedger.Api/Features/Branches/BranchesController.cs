using Dapper;
using FeeLedger.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Npgsql;

namespace FeeLedger.Api.Features.Branches;

public class BranchDto
{
    public Guid BranchId { get; set; }
    public int BranchNo { get; set; }
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public record CreateBranchRequest(string? Name, int? BranchNo);

[Route("branches")]
public class BranchesController : ControllerBase
{
    private readonly NpgsqlDataSource db;
    private readonly ICacheService cache;

    public BranchesController(NpgsqlDataSource db, ICacheService cache)
    {
        this.db = db;
        this.cache = cache;
    }

    // একসাথে অনেকে branch তৈরি করলে নতুন BranchNo বাছাই যেন সিরিয়ালে হয়
    private const long BranchNoLockKey = 7_265_002;

    // মুছে ফেলার সাথে পড়ার দৌড় হলে ভুল cache কতক্ষণ থাকবে তার সীমা
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var rows = await cache.GetOrCreateAsync(CacheKeys.Branches, CacheTtl, async () =>
        {
            await using var conn = await db.OpenConnectionAsync();
            var list = await conn.QueryAsync<BranchDto>(
                "SELECT BranchId, BranchNo, Name, CreatedAt FROM tblBranch ORDER BY BranchNo");
            return list.ToList();
        });
        return Ok(rows);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateBranchRequest? req)
    {
        var name = req?.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw AppException.BadRequest("BRANCH_NAME_REQUIRED", "Branch-এর নাম লিখুন।");
        if (name.Length > 100)
            throw AppException.BadRequest("BRANCH_NAME_TOO_LONG", "Branch-এর নাম ১০০ অক্ষরের বেশি হতে পারবে না।");
        if (req!.BranchNo is { } requested && (requested < 1 || requested > 999))
            throw AppException.BadRequest("BRANCH_NO_INVALID", "Branch নম্বর ১ থেকে ৯৯৯-এর মধ্যে হতে হবে।");

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            int branchNo;
            if (req.BranchNo is { } given)
            {
                branchNo = given;
            }
            else
            {
                await conn.ExecuteAsync("SELECT pg_advisory_xact_lock(@k)", new { k = BranchNoLockKey }, tx);
                branchNo = await conn.ExecuteScalarAsync<int>(
                    "SELECT COALESCE(MAX(BranchNo), 0) + 1 FROM tblBranch", transaction: tx);
                if (branchNo > 999)
                    throw AppException.Unprocessable("BRANCH_LIMIT", "সর্বোচ্চ ৯৯৯টি branch তৈরি করা যায়।");
            }

            var branch = await conn.QuerySingleAsync<BranchDto>(
                @"INSERT INTO tblBranch (BranchNo, Name) VALUES (@branchNo, @name)
                  RETURNING BranchId, BranchNo, Name, CreatedAt",
                new { branchNo, name }, tx);

            await conn.ExecuteAsync(
                "INSERT INTO tblBranchReceiptCounter (BranchId, LastSeq) VALUES (@id, 0)",
                new { id = branch.BranchId }, tx);

            await tx.CommitAsync();
            await cache.RemoveAsync(CacheKeys.Branches);
            return Created($"/branches/{branch.BranchId}", branch);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            if (Is(ex, "UQ_tblBranch_BranchNo"))
                throw AppException.Conflict("BRANCH_NO_EXISTS", "এই branch নম্বর আগেই অন্য branch-কে দেওয়া হয়েছে।");
            throw AppException.Conflict("BRANCH_NAME_EXISTS", "এই নামে আগেই একটি branch আছে।");
        }
    }

    // Postgres constraint-এর নাম ছোট হাতের করে রাখে
    private static bool Is(PostgresException ex, string constraint) =>
        string.Equals(ex.ConstraintName, constraint, StringComparison.OrdinalIgnoreCase);
}
