using Xunit;

namespace FeeLedger.Tests;

[Collection("api")]
public class DashboardTests(TestApp app)
{
    private Api Api => app.Api;

    // সব test একই database ব্যবহার করে, তাই আগে-পরে পার্থক্য মিলিয়ে দেখি
    [Fact]
    public async Task Counts_and_money_follow_admissions_payments_and_reversals()
    {
        var before = await Api.Get("/dashboard");
        Assert.Equal(200, before.Code);

        var b1 = await Api.NewBranch();
        var b2 = await Api.NewBranch();
        var p = await Api.NewProgram(10000, 20000);          // 1 program, 2 course
        var s1 = await Api.Admit(b1, p);                     // payable 30000
        var s2 = await Api.Admit(b1, p, 10);                 // payable 27000
        var s3 = await Api.Admit(b2, p, null, new[] { 0 });  // payable 10000
        var pay = await Api.Pay(s1, b1, 5000);
        await Api.Pay(s2, b1, 27000);                        // s2 পুরো শোধ
        var lost = await Api.Pay(s3, b2, 4000);
        Assert.Equal(201, (await Api.Reverse(lost.Id("paymentId"))).Code); // reverse হওয়া টাকা জমা ধরা হবে না

        var after = await Api.Get("/dashboard");
        Assert.Equal(2, after.Int("branchCount") - before.Int("branchCount"));
        Assert.Equal(1, after.Int("programCount") - before.Int("programCount"));
        Assert.Equal(2, after.Int("courseCount") - before.Int("courseCount"));
        Assert.Equal(3, after.Int("studentCount") - before.Int("studentCount"));
        Assert.Equal(2, after.Int("studentsWithDue") - before.Int("studentsWithDue")); // s1 ও s3 (s2 শোধ)
        Assert.Equal(30000 + 27000 + 10000, after["totalPayable"].GetInt64() - before["totalPayable"].GetInt64());
        Assert.Equal(5000 + 27000, after["totalPaid"].GetInt64() - before["totalPaid"].GetInt64());
        Assert.Equal(25000 + 0 + 10000, after["totalDue"].GetInt64() - before["totalDue"].GetInt64());

        // due = payable − paid সবসময় মেলে
        Assert.Equal(after["totalPayable"].GetInt64() - after["totalPaid"].GetInt64(), after["totalDue"].GetInt64());

        // branch অনুযায়ী ভাগ
        var rows = after["branches"].EnumerateArray().ToList();
        var r1 = rows.Single(r => r.GetProperty("branchId").GetGuid() == b1.Id);
        Assert.Equal(2, r1.GetProperty("studentCount").GetInt32());
        Assert.Equal(1, r1.GetProperty("studentsWithDue").GetInt32());
        Assert.Equal(25000, r1.GetProperty("totalDue").GetInt64());
        var r2 = rows.Single(r => r.GetProperty("branchId").GetGuid() == b2.Id);
        Assert.Equal(1, r2.GetProperty("studentCount").GetInt32());
        Assert.Equal(10000, r2.GetProperty("totalDue").GetInt64()); // reverse-এর পর পুরো due ফিরেছে
        // branch-তালিকার যোগফল ওপরের সংখ্যার সাথে মেলে
        Assert.Equal(after["totalDue"].GetInt64(), rows.Sum(r => r.GetProperty("totalDue").GetInt64()));
        Assert.Equal(after.Int("studentCount"), rows.Sum(r => r.GetProperty("studentCount").GetInt32()));
    }

    [Fact]
    public async Task Todays_collection_counts_payments_and_reversals_on_their_own_day()
    {
        var before = await Api.Get("/dashboard");
        var b = await Api.NewBranch();
        var p = await Api.NewProgram(10000);
        var s = await Api.Admit(b, p);

        await Api.Pay(s, b, 3000);                                   // আজ
        var gone = await Api.Pay(s, b, 2000);                        // আজ, পরে reverse
        await Api.Pay(s, b, 1000, "2020-03-14T10:00:00+06:00");      // পুরনো দিন — আজকের সংখ্যায় আসবে না
        Assert.Equal(201, (await Api.Reverse(gone.Id("paymentId"))).Code);

        var after = await Api.Get("/dashboard");
        Assert.Equal(2, after.Int("todayPaymentCount") - before.Int("todayPaymentCount"));
        Assert.Equal(5000, after["todayPaymentTotal"].GetInt64() - before["todayPaymentTotal"].GetInt64());
        Assert.Equal(2000, after["todayReversalTotal"].GetInt64() - before["todayReversalTotal"].GetInt64());
        Assert.Equal(3000, after["todayNet"].GetInt64() - before["todayNet"].GetInt64());
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", after["today"].GetString()!);
    }

    [Fact]
    public async Task Branch_without_students_still_appears_with_zero_figures()
    {
        var b = await Api.NewBranch();
        var r = await Api.Get("/dashboard");
        var row = r["branches"].EnumerateArray().Single(x => x.GetProperty("branchId").GetGuid() == b.Id);
        Assert.Equal(0, row.GetProperty("studentCount").GetInt32());
        Assert.Equal(0, row.GetProperty("totalDue").GetInt64());
    }
}
