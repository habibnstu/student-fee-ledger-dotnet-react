using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using FeeLedger.Api.Infrastructure;
using FeeLedger.Api.Models;
using Npgsql;

namespace FeeLedger.Api.BusinessLayer;

public class ProgramsService
{
    private readonly NpgsqlDataSource db;
    private readonly ICacheService cache;

    public ProgramsService(NpgsqlDataSource db, ICacheService cache)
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

    public async Task<List<ProgramDto>> GetAll()
    {
        var list = await cache.GetOrCreateAsync(CacheKeys.Programs, CacheTtl, () => LoadAllFromDb(db));
        return list;
    }

    public async Task<ProgramDto> Create(CreateProgramRequest? req)
    {
        var name = req?.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw AppException.BadRequest("PROGRAM_NAME_REQUIRED", "Enter the program name.");
        if (name.Length > 150)
            throw AppException.BadRequest("PROGRAM_NAME_TOO_LONG", "The program name cannot be longer than 150 characters.");

        var courses = req!.Courses ?? new();
        if (courses.Count == 0)
            throw AppException.BadRequest("COURSES_REQUIRED", "Add at least one course.");
        if (courses.Count > MaxCourses)
            throw AppException.BadRequest("TOO_MANY_COURSES", $"A program can have at most {MaxCourses} courses.");

        var cleaned = new List<(string Name, int Fee)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < courses.Count; i++)
        {
            var n = i + 1;
            var courseName = courses[i]?.Name?.Trim();
            if (string.IsNullOrEmpty(courseName))
                throw AppException.BadRequest("COURSE_NAME_REQUIRED", $"Enter a name for course {n}.");
            if (courseName.Length > 150)
                throw AppException.BadRequest("COURSE_NAME_TOO_LONG", $"The name of course {n} cannot be longer than 150 characters.");
            if (!seen.Add(courseName))
                throw AppException.BadRequest("COURSE_NAME_DUPLICATE", $"A program cannot have two courses named \"{courseName}\".");
            var fee = ValidateFee(courses[i]!.Fee, $"Course {n}:");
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
            throw AppException.Conflict("PROGRAM_NAME_EXISTS", "A program with this name already exists.");
        }

        await cache.RemoveAsync(CacheKeys.Programs);
        return program;
    }

    public async Task<CourseDto> UpdateFee(Guid courseId, UpdateCourseFeeRequest? req)
    {
        var fee = ValidateFee(req?.Fee, "");

        await using var conn = await db.OpenConnectionAsync();
        var course = await conn.QuerySingleOrDefaultAsync<CourseDto>(
            "UPDATE tblCourse SET Fee = @fee WHERE CourseId = @courseId RETURNING CourseId, ProgramId, Name, Fee",
            new { fee, courseId });
        if (course is null)
            throw AppException.NotFound("COURSE_NOT_FOUND", "Course not found.");

        await cache.RemoveAsync(CacheKeys.Programs);
        return course;
    }

    private static int ValidateFee(int? fee, string who)
    {
        if (fee is null)
            throw AppException.BadRequest("FEE_REQUIRED", $"{who} Enter the fee.".Trim());
        if (fee < 0 || fee > MaxFee)
            throw AppException.BadRequest("FEE_INVALID", $"{who} The fee must be a whole number between 0 and {MaxFee:N0}.".Trim());
        return fee.Value;
    }
}
