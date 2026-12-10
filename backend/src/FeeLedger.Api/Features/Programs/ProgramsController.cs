using Dapper;
using FeeLedger.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Npgsql;

namespace FeeLedger.Api.Features.Programs;

public class CourseDto
{
    public Guid CourseId { get; set; }
    public Guid ProgramId { get; set; }
    public string Name { get; set; } = "";
    public int Fee { get; set; }
}

public class ProgramDto
{
    public Guid ProgramId { get; set; }
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public List<CourseDto> Courses { get; set; } = new();
}

public record CreateCourseRequest(string? Name, int? Fee);
public record CreateProgramRequest(string? Name, List<CreateCourseRequest>? Courses);
public record UpdateCourseFeeRequest(int? Fee);

[Route("")]
public class ProgramsController : ControllerBase
{
    private readonly NpgsqlDataSource db;
    private readonly ICacheService cache;

    public ProgramsController(NpgsqlDataSource db, ICacheService cache)
    {
        this.db = db;
        this.cache = cache;
    }

    public const int MaxFee = 10_000_000;
    private const int MaxCourses = 50;
    // Redis-এ কত সময় থাকবে। লেখার সময় cache মুছে ফেলা হয়; এটা শুধু মুছে ফেলার সাথে পড়ার দৌড় হলে ভুল cache কতক্ষণ থাকবে তার সীমা।
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Cache ছাড়া সরাসরি DB থেকে program ও course আনে। ভর্তির (F3) সময় fee সবসময় এই পথে
    /// (বা transaction-এর ভেতরে) পড়তে হবে — cache থেকে নয়, কারণ হিসাবে ভুল fee ঢুকলে সেটা ধরা পড়বে না।
    /// </summary>
    public static async Task<List<ProgramDto>> LoadAllFromDb(NpgsqlDataSource db)
    {
        await using var conn = await db.OpenConnectionAsync();
        var programs = (await conn.QueryAsync<ProgramDto>(
            "SELECT ProgramId, Name, CreatedAt FROM tblProgram ORDER BY CreatedAt, Name")).ToList();
        var courses = await conn.QueryAsync<CourseDto>(
            "SELECT CourseId, ProgramId, Name, Fee FROM tblCourse ORDER BY SortOrder");

        var byProgram = programs.ToDictionary(p => p.ProgramId);
        foreach (var c in courses)
            if (byProgram.TryGetValue(c.ProgramId, out var p)) p.Courses.Add(c);
        return programs;
    }

    [HttpGet("programs")]
    public async Task<IActionResult> GetAll()
    {
        var list = await cache.GetOrCreateAsync(CacheKeys.Programs, CacheTtl, () => LoadAllFromDb(db));
        return Ok(list);
    }

    [HttpPost("programs")]
    public async Task<IActionResult> Create([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateProgramRequest? req)
    {
        var name = req?.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw AppException.BadRequest("PROGRAM_NAME_REQUIRED", "Program-এর নাম লিখুন।");
        if (name.Length > 150)
            throw AppException.BadRequest("PROGRAM_NAME_TOO_LONG", "Program-এর নাম ১৫০ অক্ষরের বেশি হতে পারবে না।");

        var courses = req!.Courses ?? new();
        if (courses.Count == 0)
            throw AppException.BadRequest("COURSES_REQUIRED", "কমপক্ষে একটা course দিন।");
        if (courses.Count > MaxCourses)
            throw AppException.BadRequest("TOO_MANY_COURSES", $"একটা program-এ সর্বোচ্চ {MaxCourses}টা course দেওয়া যায়।");

        var cleaned = new List<(string Name, int Fee)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < courses.Count; i++)
        {
            var n = i + 1;
            var courseName = courses[i]?.Name?.Trim();
            if (string.IsNullOrEmpty(courseName))
                throw AppException.BadRequest("COURSE_NAME_REQUIRED", $"{n} নম্বর course-এর নাম লিখুন।");
            if (courseName.Length > 150)
                throw AppException.BadRequest("COURSE_NAME_TOO_LONG", $"{n} নম্বর course-এর নাম ১৫০ অক্ষরের বেশি হতে পারবে না।");
            if (!seen.Add(courseName))
                throw AppException.BadRequest("COURSE_NAME_DUPLICATE", $"\"{courseName}\" নামে একই program-এ দুইটা course দেওয়া যাবে না।");
            var fee = ValidateFee(courses[i]!.Fee, $"{n} নম্বর course-এর");
            cleaned.Add((courseName, fee));
        }

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        ProgramDto program;
        try
        {
            program = await conn.QuerySingleAsync<ProgramDto>(
                "INSERT INTO tblProgram (Name) VALUES (@name) RETURNING ProgramId, Name, CreatedAt",
                new { name }, tx);

            for (var i = 0; i < cleaned.Count; i++)
            {
                var course = await conn.QuerySingleAsync<CourseDto>(
                    @"INSERT INTO tblCourse (ProgramId, Name, Fee, SortOrder)
                      VALUES (@programId, @name, @fee, @sortOrder)
                      RETURNING CourseId, ProgramId, Name, Fee",
                    new { programId = program.ProgramId, name = cleaned[i].Name, fee = cleaned[i].Fee, sortOrder = i }, tx);
                program.Courses.Add(course);
            }

            await tx.CommitAsync();
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw AppException.Conflict("PROGRAM_NAME_EXISTS", "এই নামে আগেই একটি program আছে।");
        }

        await cache.RemoveAsync(CacheKeys.Programs);
        return Created($"/programs/{program.ProgramId}", program);
    }

    [HttpPatch("courses/{courseId:guid}")]
    public async Task<IActionResult> UpdateFee(Guid courseId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] UpdateCourseFeeRequest? req)
    {
        var fee = ValidateFee(req?.Fee, "");

        await using var conn = await db.OpenConnectionAsync();
        var course = await conn.QuerySingleOrDefaultAsync<CourseDto>(
            "UPDATE tblCourse SET Fee = @fee WHERE CourseId = @courseId RETURNING CourseId, ProgramId, Name, Fee",
            new { fee, courseId });
        if (course is null)
            throw AppException.NotFound("COURSE_NOT_FOUND", "এই course পাওয়া যায়নি।");

        await cache.RemoveAsync(CacheKeys.Programs);
        return Ok(course);
    }

    private static int ValidateFee(int? fee, string who)
    {
        if (fee is null)
            throw AppException.BadRequest("FEE_REQUIRED", $"{who} fee লিখুন।".Trim());
        if (fee < 0 || fee > MaxFee)
            throw AppException.BadRequest("FEE_INVALID", $"{who} fee ০ থেকে {MaxFee:N0} টাকার মধ্যে একটা পূর্ণ সংখ্যা হতে হবে।".Trim());
        return fee.Value;
    }
}
