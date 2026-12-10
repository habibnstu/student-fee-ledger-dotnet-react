using Xunit;

namespace FeeLedger.Tests;

[Collection("api")]
public class PaymentTests(TestApp app)
{
    private Api Api => app.Api;

    [Fact]
    public async Task Receipt_is_ten_digits_branchNo_plus_seven_digit_sequence_and_gap_free_even_after_failures()
    {
        var b = await Api.NewBranch();
        var p = await Api.NewProgram(10000);
        var s = await Api.Admit(b, p);

        var r1 = await Api.Pay(s, b, 1000);
        Assert.Equal(201, r1.Code);
        var prefix = b.No.ToString("D3");
        Assert.Equal(prefix + "0000001", r1["receiptNo"].GetString());

        // ব্যর্থ চেষ্টা (due-র বেশি, ভুল amount) receipt নম্বর খরচ করে না
        Assert.Equal(422, (await Api.Pay(s, b, 999_999)).Code);
        Assert.Equal(400, (await Api.Pay(s, b, 0)).Code);
        Assert.Equal(400, (await Api.Pay(s, b, -5)).Code);

        var r2 = await Api.Pay(s, b, 1000);
        Assert.Equal(prefix + "0000002", r2["receiptNo"].GetString());
    }

    [Fact]
    public async Task Paying_more_than_due_is_422_with_bangla_message_and_due_unchanged()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(5000));
        Assert.Equal(201, (await Api.Pay(s, b, 3000)).Code);

        var over = await Api.Pay(s, b, 2001); // due 2000
        Assert.Equal(422, over.Code);
        Assert.Equal("AMOUNT_EXCEEDS_DUE", over.ErrorCode);
        Assert.Contains("2000", over.Message);

        Assert.Equal(2000, (await Api.Student(s)).Int("due"));
        Assert.Equal(201, (await Api.Pay(s, b, 2000)).Code);   // ঠিক due-র সমান চলে
        Assert.Equal(0, (await Api.Student(s)).Int("due"));
        Assert.Equal(422, (await Api.Pay(s, b, 1)).Code);      // পুরো শোধের পর ১ টাকাও নয়
    }

    [Fact]
    public async Task Same_idempotency_key_returns_the_same_payment_once()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(10000));
        var key = Guid.NewGuid().ToString();

        var first = await Api.Pay(s, b, 700, key: key);
        var again = await Api.Pay(s, b, 700, key: key);
        Assert.Equal(201, first.Code);
        Assert.Equal(200, again.Code);
        Assert.Equal(first.Id("paymentId"), again.Id("paymentId"));
        Assert.Equal(first["receiptNo"].GetString(), again["receiptNo"].GetString());
        Assert.Equal(700, (await Api.Student(s)).Int("totalPaid"));

        // একই key কিন্তু অন্য তথ্য → 409
        var different = await Api.Pay(s, b, 701, key: key);
        Assert.Equal(409, different.Code);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", different.ErrorCode);
    }

    [Fact]
    public async Task Missing_idempotency_key_is_400()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(1000));
        var r = await Api.Post($"/students/{s}/payments", new { amount = 100, branchId = b.Id });
        Assert.Equal(400, r.Code);
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", r.ErrorCode);
    }

    [Fact]
    public async Task ReceivedAt_in_the_future_is_400_and_garbage_is_400()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(1000));

        var future = DateTimeOffset.UtcNow.AddMinutes(5).ToString("o");
        var r = await Api.Pay(s, b, 100, receivedAt: future);
        Assert.Equal(400, r.Code);
        Assert.Equal("RECEIVED_AT_FUTURE", r.ErrorCode);

        foreach (var bad in new[] { "yesterday", "2026-12-08", "12/08/2026 10:00" })
            Assert.Equal(400, (await Api.Pay(s, b, 100, receivedAt: bad)).Code);

        // এখন বা অতীতের চলে
        Assert.Equal(201, (await Api.Pay(s, b, 100, receivedAt: DateTimeOffset.UtcNow.AddMinutes(-5).ToString("o"))).Code);
    }

    [Fact]
    public async Task Receipt_uses_the_branch_where_money_was_taken_not_the_admission_branch()
    {
        var admissionBranch = await Api.NewBranch();
        var cashierBranch = await Api.NewBranch();
        var s = await Api.Admit(admissionBranch, await Api.NewProgram(1000));
        var r = await Api.Pay(s, cashierBranch, 100);
        Assert.Equal(201, r.Code);
        Assert.StartsWith(cashierBranch.No.ToString("D3"), r["receiptNo"].GetString());
        Assert.Equal(cashierBranch.Id, r.Id("branchId"));
    }

    [Fact]
    public async Task Unknown_student_or_branch_is_404()
    {
        var b = await Api.NewBranch();
        Assert.Equal(404, (await Api.Pay(Guid.NewGuid(), b, 100)).Code);
        var s = await Api.Admit(b, await Api.NewProgram(1000));
        Assert.Equal(404, (await Api.Pay(s, new BranchInfo(Guid.NewGuid(), 999), 100)).Code);
    }

    [Fact]
    public async Task Payment_cannot_be_updated_or_deleted_even_directly_in_the_database()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(1000));
        var pay = await Api.Pay(s, b, 100);
        var id = pay.Id("paymentId");

        var upd = await Assert.ThrowsAnyAsync<Exception>(() => app.ExecuteAsync("UPDATE tblPayment SET Amount = 1 WHERE PaymentId = @id", ("id", id)));
        Assert.Contains("append-only", upd.Message);
        var del = await Assert.ThrowsAnyAsync<Exception>(() => app.ExecuteAsync("DELETE FROM tblPayment WHERE PaymentId = @id", ("id", id)));
        Assert.Contains("append-only", del.Message);
        Assert.Equal(100, (await Api.Student(s)).Int("totalPaid"));
    }
}
