using Xunit;

namespace FeeLedger.Tests;

[Collection("api")]
public class ReversalTests(TestApp app)
{
    private Api Api => app.Api;

    [Fact]
    public async Task Reverse_restores_due_keeps_the_receipt_number_and_second_reverse_is_409()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(10000));
        var p1 = await Api.Pay(s, b, 3000);
        await Api.Pay(s, b, 2000);
        Assert.Equal(5000, (await Api.Student(s)).Int("due"));

        var rev = await Api.Reverse(p1.Id("paymentId"), "ভুল student");
        Assert.Equal(201, rev.Code);
        Assert.Equal(p1["receiptNo"].GetString(), rev["receiptNo"].GetString());
        Assert.Equal(2000, rev.Int("totalPaid"));
        Assert.Equal(8000, rev.Int("due"));

        var again = await Api.Reverse(p1.Id("paymentId"), "আবার");
        Assert.Equal(409, again.Code);
        Assert.Equal("ALREADY_REVERSED", again.ErrorCode);
        Assert.Equal(8000, (await Api.Student(s)).Int("due")); // দ্বিতীয়বারে কিছু বদলায়নি

        // reverse-এর পর ওই টাকা আবার নেওয়া যায়, receipt নম্বর পুনঃব্যবহার হয় না
        var next = await Api.Pay(s, b, 100);
        Assert.EndsWith("0000003", next["receiptNo"].GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Reason_is_mandatory(string? reason)
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(1000));
        var p = await Api.Pay(s, b, 100);
        var r = await Api.Reverse(p.Id("paymentId"), reason);
        Assert.Equal(400, r.Code);
        Assert.Equal("REASON_REQUIRED", r.ErrorCode);
        Assert.Equal(100, (await Api.Student(s)).Int("totalPaid")); // কিছু reverse হয়নি
    }

    [Fact]
    public async Task Unknown_payment_is_404()
    {
        Assert.Equal(404, (await Api.Reverse(Guid.NewGuid())).Code);
    }

    [Fact]
    public async Task Reversal_cannot_be_updated_deleted_or_duplicated_in_the_database()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(1000));
        var pid = (await Api.Pay(s, b, 100)).Id("paymentId");
        Assert.Equal(201, (await Api.Reverse(pid)).Code);

        var upd = await Assert.ThrowsAnyAsync<Exception>(() => app.ExecuteAsync("UPDATE tblPaymentReversal SET Reason = 'x' WHERE PaymentId = @id", ("id", pid)));
        Assert.Contains("append-only", upd.Message);
        var del = await Assert.ThrowsAnyAsync<Exception>(() => app.ExecuteAsync("DELETE FROM tblPaymentReversal WHERE PaymentId = @id", ("id", pid)));
        Assert.Contains("append-only", del.Message);

        // API বাদ দিয়ে সরাসরি দ্বিতীয় reversal: UNIQUE(PaymentId) আটকায়
        var dup = await Assert.ThrowsAnyAsync<Exception>(() => app.ExecuteAsync(
            "INSERT INTO tblPaymentReversal (PaymentId, Reason, ReversedAt) VALUES (@id, 'dup', now())", ("id", pid)));
        Assert.Contains("uq_tblpaymentreversal_paymentid", dup.Message);
    }
}
