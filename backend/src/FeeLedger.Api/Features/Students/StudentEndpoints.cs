using FeeLedger.Api.Features.Payments;
using System.Text.RegularExpressions;
using Dapper;
using FeeLedger.Api.Infrastructure;
using Npgsql;

namespace FeeLedger.Api.Features.Students;

public class StudentCourseDto
{
    public Guid CourseId { get; set; }
    public string CourseName { get; set; } = "";
    public int Fee { get; set; }
    public int Discount { get; set; }
    public int Payable { get; set; }
}

public class StudentDto
{
    public Guid StudentId { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public Guid ProgramId { get; set; }
    public string ProgramName { get; set; } = "";
    public decimal DiscountPercent { get; set; }
    public int DiscountBp { get; set; }
    public int TotalFee { get; set; }
    public int TotalDiscount { get; set; }
    public int TotalPayable { get; set; }
    // reverse না হওয়া সব payment-এর যোগফল (StudentSql.PaidAmount)।
    public int TotalPaid { get; set; }
    // due কখনো column-এ জমা থাকে না; প্রতিবার totalPayable − totalPaid থেকে বের হয়।
    public int Due => TotalPayable - TotalPaid;
    public DateTime CreatedAt { get; set; }
    public List<StudentCourseDto> Courses { get; set; } = new();
}

public class StudentDetailDto : StudentDto
{
    // এই student-এর payment, নতুন আগে। (reversal F6-এ যোগ হবে)
    public List<PaymentDto> Payments { get; set; } = new();
}

public class StudentListItemDto
{
    public Guid StudentId { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public Guid ProgramId { get; set; }
    public string ProgramName { get; set; } = "";
    public int TotalPayable { get; set; }
    public int TotalPaid { get; set; }
    public int Due => TotalPayable - TotalPaid;
    public DateTime CreatedAt { get; set; }
}

public record StudentListResponse(List<StudentListItemDto> Items, int Total, int Limit, int Offset);

public record CreateStudentRequest(
    string? Name,
    string? Mobile,
    Guid? BranchId,
    Guid? ProgramId,
    List<Guid>? CourseIds,
    decimal? DiscountPercent);

public static class StudentEndpoints
{
    private const int MaxCourses = 50;
    private static readonly Regex MobilePattern = new(@"^01[3-9]\d{8}$", RegexOptions.Compiled);

    public static void MapStudentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/students").WithTags("Students");
        group.MapPost("", Create);
        group.MapGet("", List);
        group.MapGet("/{studentId:guid}", GetById);
    }

    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    /// <summary>
    /// সব student, due সহ। q দিলে নাম (অংশ মিললেই) বা মোবাইল (অংশ মিললেই) দিয়ে খোঁজে।
    /// পাতা ভাগ করা: ভর্তির মৌসুমে হাজার হাজার student একসাথে আনা হয় না।
    /// </summary>
    private static async Task<IResult> List(string? q, int? limit, int? offset, NpgsqlDataSource db)
    {
        var take = limit ?? DefaultPageSize;
        var skip = offset ?? 0;
        if (take < 1 || skip < 0)
            throw AppException.BadRequest("PAGING_INVALID", "পাতার সংখ্যা ঠিক নয়।");
        take = Math.Min(take, MaxPageSize);

        var search = q?.Trim();
        if (search is { Length: > 100 })
            throw AppException.BadRequest("SEARCH_TOO_LONG", "খোঁজার লেখা ১০০ অক্ষরের বেশি হতে পারবে না।");

        var parameters = new DynamicParameters();
        var where = "";
        if (!string.IsNullOrEmpty(search))
        {
            parameters.Add("namePattern", "%" + EscapeLike(search) + "%");
            where = @"WHERE s.Name ILIKE @namePattern ESCAPE '\'";

            // সংখ্যা (বাংলা অঙ্ক, +88, ফাঁকা, '-' সহ) হলে মোবাইলেও খুঁজি
            var digits = MobileDigits(search);
            if (digits is not null)
            {
                parameters.Add("mobilePattern", "%" + digits + "%");
                where += " OR s.Mobile LIKE @mobilePattern";
            }
        }
        parameters.Add("take", take);
        parameters.Add("skip", skip);

        await using var conn = await db.OpenConnectionAsync();
        var total = await conn.ExecuteScalarAsync<int>($"SELECT count(*) FROM tblStudent s {where}", parameters);

        var items = (await conn.QueryAsync<StudentListItemDto>(
            $@"SELECT s.StudentId, s.Name, s.Mobile, s.BranchId, b.Name AS BranchName,
                      s.ProgramId, p.Name AS ProgramName, s.TotalPayable, {StudentSql.PaidAmount("s.StudentId")} AS TotalPaid, s.CreatedAt
               FROM tblStudent s
               JOIN tblBranch b ON b.BranchId = s.BranchId
               JOIN tblProgram p ON p.ProgramId = s.ProgramId
               {where}
               ORDER BY s.CreatedAt DESC, s.StudentId
               LIMIT @take OFFSET @skip", parameters)).ToList();

        return Results.Ok(new StudentListResponse(items, total, take, skip));
    }

    private static async Task<IResult> GetById(Guid studentId, NpgsqlDataSource db)
    {
        await using var conn = await db.OpenConnectionAsync();
        var student = await conn.QuerySingleOrDefaultAsync<StudentDetailDto>(
            $@"SELECT s.StudentId, s.Name, s.Mobile, s.BranchId, b.Name AS BranchName,
                     s.ProgramId, p.Name AS ProgramName, s.DiscountBp,
                     s.TotalFee, s.TotalDiscount, s.TotalPayable, {StudentSql.PaidAmount("s.StudentId")} AS TotalPaid, s.CreatedAt
              FROM tblStudent s
              JOIN tblBranch b ON b.BranchId = s.BranchId
              JOIN tblProgram p ON p.ProgramId = s.ProgramId
              WHERE s.StudentId = @studentId", new { studentId })
            ?? throw AppException.NotFound("STUDENT_NOT_FOUND", "এই student পাওয়া যায়নি।");

        student.DiscountPercent = student.DiscountBp / 100m;

        // course-wise fee ও discount ভর্তির সময়ের সেভ করা মান; tblCourse.Fee এখানে পড়া হয় না
        var courses = await conn.QueryAsync<StudentCourseDto>(
            @"SELECT sc.CourseId, c.Name AS CourseName, sc.FeeAtAdmission AS Fee, sc.DiscountAmount AS Discount,
                     sc.FeeAtAdmission - sc.DiscountAmount AS Payable
              FROM tblStudentCourse sc
              JOIN tblCourse c ON c.CourseId = sc.CourseId
              WHERE sc.StudentId = @studentId
              ORDER BY c.SortOrder", new { studentId });
        student.Courses.AddRange(courses);

        // payment-এর তালিকা (reverse হওয়াগুলোও, কারণসহ), নতুন আগে
        var payments = await conn.QueryAsync<PaymentDto>(
            @"SELECT p.PaymentId, p.StudentId, p.BranchId, b.Name AS BranchName, p.ReceiptNo, p.Amount, p.ReceivedAt,
                     r.ReversedAt, r.Reason AS ReversalReason
              FROM tblPayment p
              JOIN tblBranch b ON b.BranchId = p.BranchId
              LEFT JOIN tblPaymentReversal r ON r.PaymentId = p.PaymentId
              WHERE p.StudentId = @studentId
              ORDER BY p.ReceivedAt DESC, p.ReceiptNo DESC", new { studentId });
        student.Payments.AddRange(payments);

        return Results.Ok(student);
    }

    // LIKE-এর বিশেষ চিহ্ন (% _ \) সাধারণ অক্ষর হিসেবে খুঁজি
    private static string EscapeLike(string s) =>
        s.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    /// <summary>শুধু অঙ্ক/ফাঁকা/'-'/'+' থাকলে ইংরেজি অঙ্কের স্ট্রিং, নইলে null। 8801… কে 01… করে।</summary>
    private static string? MobileDigits(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in s)
        {
            if (c is >= '0' and <= '9') sb.Append(c);
            else if (c is >= '০' and <= '৯') sb.Append((char)('0' + (c - '০')));
            else if (char.IsWhiteSpace(c) || c is '-' or '+') continue;
            else return null;
        }
        var digits = sb.ToString();
        if (digits.StartsWith("8801")) digits = digits[2..];
        return digits.Length == 0 ? null : digits;
    }

    private static async Task<IResult> Create(CreateStudentRequest? req, NpgsqlDataSource db)
    {
        // ---- input যাচাই ----
        var name = req?.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw AppException.BadRequest("STUDENT_NAME_REQUIRED", "Student-এর নাম লিখুন।");
        if (name.Length > 150)
            throw AppException.BadRequest("STUDENT_NAME_TOO_LONG", "Student-এর নাম ১৫০ অক্ষরের বেশি হতে পারবে না।");

        var mobile = NormalizeMobile(req!.Mobile);
        if (mobile is null)
            throw AppException.BadRequest("MOBILE_INVALID", "মোবাইল নম্বর ঠিক নয়। ১১ digit-এর নম্বর লিখুন, যেমন 01712345678।");

        if (req.BranchId is null)
            throw AppException.BadRequest("BRANCH_REQUIRED", "কোন branch-এ ভর্তি হচ্ছে সেটা বাছুন।");
        if (req.ProgramId is null)
            throw AppException.BadRequest("PROGRAM_REQUIRED", "Program বাছুন।");

        var courseIds = req.CourseIds ?? new();
        if (courseIds.Count == 0)
            throw AppException.BadRequest("COURSES_REQUIRED", "কমপক্ষে একটা course বাছুন।");
        if (courseIds.Count > MaxCourses || courseIds.Distinct().Count() != courseIds.Count)
            throw AppException.BadRequest("COURSES_INVALID", "Course-এর তালিকা ঠিক নয়। একই course দুইবার দেওয়া যায় না।");

        var percent = req.DiscountPercent ?? 0m;
        if (percent < 0 || percent > 100)
            throw AppException.BadRequest("DISCOUNT_RANGE", "Discount ০ থেকে ১০০ শতাংশের মধ্যে হতে হবে।");
        var bpExact = percent * 100m;
        if (bpExact != decimal.Truncate(bpExact))
            throw AppException.BadRequest("DISCOUNT_DECIMALS", "Discount-এ দশমিকের পর সর্বোচ্চ ২ ঘর দেওয়া যায়।");
        var bp = (int)bpExact;

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        var branchName = await conn.QuerySingleOrDefaultAsync<string>(
            "SELECT Name FROM tblBranch WHERE BranchId = @id", new { id = req.BranchId }, tx)
            ?? throw AppException.NotFound("BRANCH_NOT_FOUND", "এই branch পাওয়া যায়নি।");
        var programName = await conn.QuerySingleOrDefaultAsync<string>(
            "SELECT Name FROM tblProgram WHERE ProgramId = @id", new { id = req.ProgramId }, tx)
            ?? throw AppException.NotFound("PROGRAM_NOT_FOUND", "এই program পাওয়া যায়নি।");

        // fee সবসময় DB থেকে, এই transaction-এ। cache থেকে কখনো নয়।
        var found = (await conn.QueryAsync<(Guid CourseId, string Name, int Fee)>(
            "SELECT CourseId, Name, Fee FROM tblCourse WHERE ProgramId = @programId AND CourseId = ANY(@ids)",
            new { programId = req.ProgramId, ids = courseIds.ToArray() }, tx)).ToDictionary(c => c.CourseId);
        if (found.Count != courseIds.Count)
            throw AppException.BadRequest("COURSE_NOT_IN_PROGRAM", "বাছা course-গুলোর কোনোটা এই program-এর নয় বা পাওয়া যায়নি। পাতাটি reload করে আবার বাছুন।");

        // ব্যবহারকারীর বাছার ক্রমেই রাখি
        var chosen = courseIds.Select(id => found[id]).ToList();
        var fees = chosen.Select(c => c.Fee).ToList();
        var shares = Money.AllocateDiscount(fees, bp);
        var totalFee = fees.Sum();
        var totalDiscount = Money.DiscountOf(totalFee, bp);

        var student = await conn.QuerySingleAsync<StudentDto>(
            @"INSERT INTO tblStudent (Name, Mobile, BranchId, ProgramId, DiscountBp, TotalFee, TotalDiscount, TotalPayable)
              VALUES (@name, @mobile, @branchId, @programId, @bp, @totalFee, @totalDiscount, @totalPayable)
              RETURNING StudentId, Name, Mobile, BranchId, ProgramId, DiscountBp, TotalFee, TotalDiscount, TotalPayable, CreatedAt",
            new
            {
                name, mobile, branchId = req.BranchId, programId = req.ProgramId, bp,
                totalFee, totalDiscount, totalPayable = totalFee - totalDiscount,
            }, tx);

        for (var i = 0; i < chosen.Count; i++)
        {
            await conn.ExecuteAsync(
                @"INSERT INTO tblStudentCourse (StudentId, CourseId, FeeAtAdmission, DiscountAmount)
                  VALUES (@studentId, @courseId, @fee, @discount)",
                new { studentId = student.StudentId, courseId = chosen[i].CourseId, fee = chosen[i].Fee, discount = shares[i] }, tx);
            student.Courses.Add(new StudentCourseDto
            {
                CourseId = chosen[i].CourseId,
                CourseName = chosen[i].Name,
                Fee = chosen[i].Fee,
                Discount = shares[i],
                Payable = chosen[i].Fee - shares[i],
            });
        }

        await tx.CommitAsync();

        student.BranchName = branchName;
        student.ProgramName = programName;
        student.DiscountPercent = student.DiscountBp / 100m;
        return Results.Created($"/students/{student.StudentId}", student);
    }

    /// <summary>বাংলা অঙ্ক, ফাঁকা, '-', +88/88 কোড সরিয়ে 01XXXXXXXXX রূপে আনে। ভুল হলে null।</summary>
    public static string? NormalizeMobile(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var chars = raw.Where(c => !char.IsWhiteSpace(c) && c != '-')
            .Select(c => c is >= '০' and <= '৯' ? (char)('0' + (c - '০')) : c)
            .ToArray();
        var s = new string(chars);
        if (s.StartsWith("+88")) s = s[3..];
        else if (s.StartsWith("88") && s.Length == 13) s = s[2..];
        return MobilePattern.IsMatch(s) ? s : null;
    }
}
