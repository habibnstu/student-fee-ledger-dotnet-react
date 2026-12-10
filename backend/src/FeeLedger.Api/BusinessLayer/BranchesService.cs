using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using FeeLedger.Api.Infrastructure;
using FeeLedger.Api.Models;
using Npgsql;

namespace FeeLedger.Api.BusinessLayer;

public class BranchesService
{
    private readonly NpgsqlDataSource db;
    private readonly ICacheService cache;

    public BranchesService(NpgsqlDataSource db, ICacheService cache)
    {
        this.db = db;
        this.cache = cache;
    }

    // একসাথে অনেকে branch তৈরি করলে নতুন BranchNo বাছাই যেন সিরিয়ালে হয়
    private const long BranchNoLockKey = 7_265_002;

    // মুছে ফেলার সাথে পড়ার দৌড় হলে ভুল cache কতক্ষণ থাকবে তার সীমা
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    public async Task<List<BranchDto>> GetAll()
    {
        var rows = await cache.GetOrCreateAsync(CacheKeys.Branches, CacheTtl, async () =>
        {
            await using var conn = await db.OpenConnectionAsync();
            var list = await conn.QueryAsync<BranchDto>(
                "SELECT BranchId, BranchNo, Name, CreatedAt FROM tblBranch ORDER BY BranchNo");
            return list.ToList();
        });
        return rows;
    }

    public async Task<BranchDto> Create(CreateBranchRequest? req)
    {
        var name = req?.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw AppException.BadRequest("BRANCH_NAME_REQUIRED", "Enter the branch name.");
        if (name.Length > 100)
            throw AppException.BadRequest("BRANCH_NAME_TOO_LONG", "The branch name cannot be longer than 100 characters.");
        if (req!.BranchNo is { } requested && (requested < 1 || requested > 999))
            throw AppException.BadRequest("BRANCH_NO_INVALID", "The branch number must be between 1 and 999.");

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
                    throw AppException.Unprocessable("BRANCH_LIMIT", "At most 999 branches can be created.");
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
            return branch;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            if (Is(ex, "UQ_tblBranch_BranchNo"))
                throw AppException.Conflict("BRANCH_NO_EXISTS", "This branch number is already used by another branch.");
            throw AppException.Conflict("BRANCH_NAME_EXISTS", "A branch with this name already exists.");
        }
    }

    // Postgres constraint-এর নাম ছোট হাতের করে রাখে
    private static bool Is(PostgresException ex, string constraint) =>
        string.Equals(ex.ConstraintName, constraint, StringComparison.OrdinalIgnoreCase);
}
