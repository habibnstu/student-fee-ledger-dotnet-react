using Xunit;

namespace FeeLedger.Tests;

/// <summary>"দিন" = বাংলাদেশের দিন (UTC+6), server যে timezone-এই চলুক। সীমানার ঠিক দুই পাশ পরীক্ষা।</summary>
[Collection("api")]
public class CollectionReportTests(TestApp app)
{
    private Api Api => app.Api;

    [Fact]
    public async Task Day_boundaries_are_Bangladesh_midnight()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(1_000_000));

        // ২০২০-০৩-১৪ বাংলাদেশের দিনের ঠিক দুই ধারে
        await Api.Pay(s, b, 100, "2020-03-13T23:59:59+06:00"); // আগের দিন
        await Api.Pay(s, b, 200, "2020-03-14T00:00:00+06:00"); // প্রথম মুহূর্ত
        await Api.Pay(s, b, 300, "2020-03-13T18:00:00Z");      // একই মুহূর্ত, UTC-তে লেখা
        await Api.Pay(s, b, 400, "2020-03-14T23:59:59.999+06:00"); // শেষ মুহূর্ত
        await Api.Pay(s, b, 500, "2020-03-15T00:00:00+06:00"); // পরের দিন

        var d = await Api.Report(b, "2020-03-14");
        Assert.Equal(200, d.Code);
        Assert.Equal(3, d.Int("paymentCount"));
        Assert.Equal(900, d.Int("paymentTotal"));
        Assert.Equal(new[] { 200, 300, 400 }, d["payments"].EnumerateArray().Select(p => p.GetProperty("amount").GetInt32()).Order().ToArray());

        Assert.Equal(100, (await Api.Report(b, "2020-03-13")).Int("paymentTotal"));
        Assert.Equal(500, (await Api.Report(b, "2020-03-15")).Int("paymentTotal"));
        Assert.Equal(0, (await Api.Report(b, "2020-03-16")).Int("paymentCount"));
    }

    [Fact]
    public async Task Reversal_counts_on_ReversedAt_day_in_the_original_payments_branch_and_old_days_do_not_change()
    {
        var admission = await Api.NewBranch();
        var cashier = await Api.NewBranch();
        var s = await Api.Admit(admission, await Api.NewProgram(1_000_000));

        var old = await Api.Pay(s, cashier, 700, "2020-03-14T10:00:00+06:00");
        var before = await Api.Report(cashier, "2020-03-14");
        Assert.Equal(700, before.Int("paymentTotal"));

        Assert.Equal(201, (await Api.Reverse(old.Id("paymentId"), "ভুল")).Code);

        // আগের দিনের report অপরিবর্তিত
        var after = await Api.Report(cashier, "2020-03-14");
        Assert.Equal(700, after.Int("paymentTotal"));
        Assert.Equal(1, after.Int("paymentCount"));
        Assert.Equal(0, after.Int("reversalCount"));
        Assert.Equal(700, after.Int("netTotal"));

        // reversal আজকের (বাংলাদেশের) দিনে, মূল payment-এর branch-এ
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(6)).ToString("yyyy-MM-dd");
        var rep = await Api.Report(cashier, today);
        Assert.Equal(1, rep.Int("reversalCount"));
        Assert.Equal(700, rep.Int("reversalTotal"));
        Assert.Equal(-700, rep.Int("netTotal"));
        Assert.Equal("ভুল", rep["reversals"][0].GetProperty("reason").GetString());

        // ভর্তির branch-এ এটা গোনা হয় না
        Assert.Equal(0, (await Api.Report(admission, today)).Int("reversalCount"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("10-12-2026")]
    [InlineData("2026-02-30")]
    [InlineData("2026-13-01")]
    [InlineData("abc")]
    [InlineData("2026-12-08T00:00")]
    public async Task Bad_date_is_400(string date)
    {
        var b = await Api.NewBranch();
        var r = await Api.Report(b, date);
        Assert.Equal(400, r.Code);
        Assert.Equal("INVALID_DATE", r.ErrorCode);
    }

    [Fact]
    public async Task Unknown_branch_is_404_and_empty_day_is_all_zero()
    {
        Assert.Equal(404, (await Api.Report(new BranchInfo(Guid.NewGuid(), 1), "2020-03-14")).Code);
        var b = await Api.NewBranch();
        var r = await Api.Report(b, "2020-03-14");
        Assert.Equal(200, r.Code);
        Assert.Equal(0, r.Int("netTotal"));
        Assert.Empty(r["payments"].EnumerateArray());
    }
}
