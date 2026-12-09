using Dapper;
using FeeLedger.Api.Infrastructure;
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

public static class BranchEndpoints
{
    // একসাথে অনেকে branch তৈরি করলে নতুন BranchNo বাছাই যেন সিরিয়ালে হয়
    private const long BranchNoLockKey = 7_265_002;

    public static void MapBranchEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/branches").WithTags("Branches");

        group.MapGet("", GetAll);
        group.MapPost("", Create);
    }

    private static async Task<IResult> GetAll(NpgsqlDataSource db)
    {
        await using var conn = await db.OpenConnectionAsync();
        var rows = await conn.QueryAsync<BranchDto>(
            "SELECT BranchId, BranchNo, Name, CreatedAt FROM tblBranch ORDER BY BranchNo");
        return Results.Ok(rows);
    }

    private static async Task<IResult> Create(CreateBranchRequest? req, NpgsqlDataSource db)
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
            return Results.Created($"/branches/{branch.BranchId}", branch);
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
