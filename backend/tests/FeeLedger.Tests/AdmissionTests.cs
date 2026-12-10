using Xunit;

namespace FeeLedger.Tests;

[Collection("api")]
public class AdmissionTests(TestApp app)
{
    private Api Api => app.Api;

    // discount = (totalFee × bp + 5000) / 10000, integer division; ঠিক .৫ হলে উপরে
    [Theory]
    [InlineData(175, 50, 88, 87)]       // 87.5 → 88 (brief-এর উদাহরণ)
    [InlineData(100, 12.5, 13, 87)]     // 12.5 → 13
    [InlineData(999, 33.33, 333, 666)]  // 332.9667 → 333
    [InlineData(5000, 0.01, 1, 4999)]   // ঠিক 0.5 → 1
    [InlineData(1000, 0.01, 0, 1000)]   // 0.1 → 0
    [InlineData(1000, 0, 0, 1000)]
    [InlineData(1000, 100, 1000, 0)]
    [InlineData(333, 33.33, 111, 222)]  // 110.9889 → 111
    public async Task Discount_rounds_half_up(int fee, double percent, int discount, int payable)
    {
        var b = await Api.NewBranch();
        var p = await Api.NewProgram(fee);
        var r = await Api.TryAdmit(b, p, percent);
        Assert.Equal(201, r.Code);
        Assert.Equal(fee, r.Int("totalFee"));
        Assert.Equal(discount, r.Int("totalDiscount"));
        Assert.Equal(payable, r.Int("totalPayable"));
        Assert.Equal(payable, r.Int("due")); // এখনো কিছু জমা নেই
    }

    [Fact]
    public async Task Discount_is_computed_on_the_total_and_course_discounts_add_up_exactly()
    {
        // প্রতিটা course আলাদা round করলে 3 × 13 = 39 হতো; মোট থেকে বের করলে 38 (37.5 → 38)
        var b = await Api.NewBranch();
        var p = await Api.NewProgram(100, 100, 100);
        var r = await Api.TryAdmit(b, p, 12.5);
        Assert.Equal(300, r.Int("totalFee"));
        Assert.Equal(38, r.Int("totalDiscount"));
        Assert.Equal(262, r.Int("totalPayable"));

        var courses = r["courses"].EnumerateArray().ToList();
        Assert.Equal(3, courses.Count);
        Assert.Equal(38, courses.Sum(c => c.GetProperty("discount").GetInt32()));
        Assert.Equal(262, courses.Sum(c => c.GetProperty("payable").GetInt32()));
        Assert.All(courses, c => Assert.Equal(c.GetProperty("fee").GetInt32() - c.GetProperty("discount").GetInt32(), c.GetProperty("payable").GetInt32()));
    }

    [Fact]
    public async Task Fee_is_snapshotted_so_later_course_fee_change_does_not_touch_old_students()
    {
        var b = await Api.NewBranch();
        var p = await Api.NewProgram(10000);
        var old = await Api.Admit(b, p, 10);
        Assert.Equal(9000, (await Api.Student(old)).Int("totalPayable"));

        var patch = await Api.Send(HttpMethod.Patch, $"/courses/{p.CourseIds[0]}", new { fee = 20000 });
        Assert.Equal(200, patch.Code);

        var after = await Api.Student(old);
        Assert.Equal(10000, after.Int("totalFee"));
        Assert.Equal(9000, after.Int("totalPayable"));
        Assert.Equal(10000, after["courses"][0].GetProperty("fee").GetInt32());

        // নতুন ভর্তি নতুন fee ধরে (cache নয়, DB থেকে)
        var fresh = await Api.Student(await Api.Admit(b, p, 10));
        Assert.Equal(20000, fresh.Int("totalFee"));
        Assert.Equal(18000, fresh.Int("totalPayable"));
    }

    [Theory]
    [InlineData(101)]
    [InlineData(-1)]
    [InlineData(12.345)]
    [InlineData(100.01)]
    public async Task Invalid_discount_is_400(double percent)
    {
        var b = await Api.NewBranch();
        var p = await Api.NewProgram(1000);
        var r = await Api.TryAdmit(b, p, percent);
        Assert.Equal(400, r.Code);
        Assert.False(string.IsNullOrWhiteSpace(r.Message));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("abcdefghijk")]
    [InlineData("01212345678")]
    [InlineData("")]
    public async Task Invalid_mobile_is_400(string mobile)
    {
        var b = await Api.NewBranch();
        var p = await Api.NewProgram(1000);
        var r = await Api.TryAdmit(b, p, mobile: mobile);
        Assert.Equal(400, r.Code);
        Assert.Equal("MOBILE_INVALID", r.ErrorCode);
    }

    [Fact]
    public async Task Course_from_another_program_is_rejected()
    {
        var b = await Api.NewBranch();
        var p1 = await Api.NewProgram(1000);
        var p2 = await Api.NewProgram(2000);
        var r = await Api.Post("/students", new { name = "X", mobile = "01712345678", branchId = b.Id, programId = p1.Id, courseIds = new[] { p2.CourseIds[0] }, discountPercent = 0 });
        Assert.Equal(400, r.Code);
        Assert.Equal("COURSE_NOT_IN_PROGRAM", r.ErrorCode);
    }

    [Fact]
    public async Task Duplicate_branch_or_program_name_is_409()
    {
        var name = "Dup-" + Guid.NewGuid().ToString("N")[..8];
        Assert.Equal(201, (await Api.Post("/branches", new { name })).Code);
        var again = await Api.Post("/branches", new { name = name.ToUpperInvariant() });
        Assert.Equal(409, again.Code);

        Assert.Equal(201, (await Api.Post("/programs", new { name, courses = new[] { new { name = "C", fee = 1 } } })).Code);
        Assert.Equal(409, (await Api.Post("/programs", new { name = $" {name} ", courses = new[] { new { name = "C", fee = 1 } } })).Code);
    }
}
