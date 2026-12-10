using Xunit;

namespace FeeLedger.Tests;

[Collection("api")]
public class DueReportTests(TestApp app)
{
    private Api Api => app.Api;

    [Fact]
    public async Task Groups_by_program_counts_only_students_with_due_and_follows_payments_and_reversals()
    {
        var branch = await Api.NewBranch();
        var other = await Api.NewBranch();
        var web = await Api.NewProgram(10000);
        var data = await Api.NewProgram(20000);

        var a = await Api.Admit(branch, web);           // due 10000
        var b = await Api.Admit(branch, web);           // পুরো শোধ → তালিকায় থাকবে না
        var c = await Api.Admit(branch, data, 10);      // payable 18000
        var elsewhere = await Api.Admit(other, web);    // অন্য branch → এই report-এ নেই
        await Api.Pay(a, branch, 4000);
        var full = await Api.Pay(b, branch, 10000);
        await Api.Pay(c, branch, 3000);

        var r = await Api.Get($"/branches/{branch.Id}/dues");
        Assert.Equal(200, r.Code);
        Assert.Equal(2, r.Int("studentCount"));           // a, c (b শোধ, elsewhere অন্য branch)
        Assert.Equal(6000 + 15000, r["totalDue"].GetInt64());
        Assert.Equal(10000 + 18000, r["totalPayable"].GetInt64());
        Assert.Equal(4000 + 3000, r["totalPaid"].GetInt64());

        var groups = r["programs"].EnumerateArray().ToList();
        Assert.Equal(2, groups.Count);
        var gWeb = groups.Single(g => g.GetProperty("programId").GetGuid() == web.Id);
        Assert.Equal(1, gWeb.GetProperty("studentCount").GetInt32());
        Assert.Equal(6000, gWeb.GetProperty("totalDue").GetInt64());
        Assert.Equal(a, gWeb.GetProperty("students")[0].GetProperty("studentId").GetGuid());
        var gData = groups.Single(g => g.GetProperty("programId").GetGuid() == data.Id);
        Assert.Equal(15000, gData.GetProperty("totalDue").GetInt64());

        // b-র payment reverse করলে b-র due ফিরে আসে এবং তালিকায় ঢোকে
        Assert.Equal(201, (await Api.Reverse(full.Id("paymentId"))).Code);
        r = await Api.Get($"/branches/{branch.Id}/dues");
        Assert.Equal(3, r.Int("studentCount"));
        Assert.Equal(6000 + 15000 + 10000, r["totalDue"].GetInt64());

        // অন্য branch-এর report-এ শুধু তার নিজের student
        var o = await Api.Get($"/branches/{other.Id}/dues");
        Assert.Equal(1, o.Int("studentCount"));
        Assert.Equal(elsewhere, o["programs"][0].GetProperty("students")[0].GetProperty("studentId").GetGuid());
    }

    [Fact]
    public async Task Students_are_sorted_by_due_descending_and_due_matches_student_details()
    {
        var branch = await Api.NewBranch();
        var p = await Api.NewProgram(10000);
        var s1 = await Api.Admit(branch, p);
        var s2 = await Api.Admit(branch, p);
        var s3 = await Api.Admit(branch, p);
        await Api.Pay(s1, branch, 9000); // due 1000
        await Api.Pay(s3, branch, 2000); // due 8000

        var r = await Api.Get($"/branches/{branch.Id}/dues");
        var list = r["programs"][0].GetProperty("students").EnumerateArray().ToList();
        Assert.Equal(new[] { s2, s3, s1 }, list.Select(x => x.GetProperty("studentId").GetGuid()).ToArray()); // 10000, 8000, 1000
        foreach (var row in list)
        {
            var d = await Api.Student(row.GetProperty("studentId").GetGuid());
            Assert.Equal(d.Int("due"), row.GetProperty("due").GetInt32());
        }
    }

    [Fact]
    public async Task Empty_branch_gives_zero_report_and_unknown_branch_is_404()
    {
        var branch = await Api.NewBranch();
        var r = await Api.Get($"/branches/{branch.Id}/dues");
        Assert.Equal(200, r.Code);
        Assert.Equal(0, r.Int("studentCount"));
        Assert.Empty(r["programs"].EnumerateArray());
        Assert.Equal(404, (await Api.Get($"/branches/{Guid.NewGuid()}/dues")).Code);
    }
}
