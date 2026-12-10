using Xunit;

namespace FeeLedger.Tests;

/// <summary>
/// একসাথে ২০০টা request: due-র বেশি টাকা কখনো নেওয়া হয় না, receipt নম্বরে gap/duplicate নেই,
/// একই key-তে একটার বেশি payment নেই, payment ও reverse মিশলেও deadlock বা 5xx নেই।
/// </summary>
[Collection("api")]
public class ConcurrencyTests(TestApp app)
{
    private Api Api => app.Api;

    private static async Task<Resp[]> Burst(int n, Func<int, Task<Resp>> work) =>
        await Task.WhenAll(Enumerable.Range(0, n).Select(i => Task.Run(() => work(i))));

    private async Task AssertReceiptsGapFree(BranchInfo b, int expectedCount)
    {
        var count = await app.ScalarAsync<long>("SELECT count(*) FROM tblPayment WHERE BranchId = @b", ("b", b.Id));
        var max = await app.ScalarAsync<long>("SELECT COALESCE(max(ReceiptSeq), 0) FROM tblPayment WHERE BranchId = @b", ("b", b.Id));
        var distinct = await app.ScalarAsync<long>("SELECT count(DISTINCT ReceiptSeq) FROM tblPayment WHERE BranchId = @b", ("b", b.Id));
        var counter = await app.ScalarAsync<long>("SELECT LastSeq FROM tblBranchReceiptCounter WHERE BranchId = @b", ("b", b.Id));
        Assert.Equal(expectedCount, count);
        Assert.Equal(expectedCount, max);       // ১ থেকে N পর্যন্ত
        Assert.Equal(expectedCount, distinct);  // duplicate নেই
        Assert.Equal(expectedCount, counter);   // ব্যর্থ চেষ্টা counter-এও gap রাখেনি
    }

    [Fact]
    public async Task Two_hundred_parallel_payments_on_one_student_never_exceed_due()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(100)); // due 100, কিন্তু ২০০টা ১-টাকার payment

        var results = await Burst(200, _ => Api.Pay(s, b, 1));

        var ok = results.Count(r => r.Code == 201);
        var over = results.Count(r => r.Code == 422);
        Assert.True(results.All(r => r.Code is 201 or 422), "অপ্রত্যাশিত status: " + string.Join(",", results.Select(r => r.Code).Distinct()));
        Assert.Equal(100, ok);
        Assert.Equal(100, over);

        var st = await Api.Student(s);
        Assert.Equal(100, st.Int("totalPaid"));
        Assert.Equal(0, st.Int("due"));
        await AssertReceiptsGapFree(b, 100); // ১০০টা ব্যর্থ চেষ্টা কোনো নম্বর খায়নি
    }

    [Fact]
    public async Task Two_hundred_parallel_payments_across_students_and_branches_have_gap_free_receipts()
    {
        var b1 = await Api.NewBranch();
        var b2 = await Api.NewBranch();
        var prog = await Api.NewProgram(1000);
        var students = new List<Guid>();
        for (var i = 0; i < 20; i++) students.Add(await Api.Admit(b1, prog));

        // ২০ জন × ১০টা ৫-টাকার payment, আধা-আধি দুই branch-এ
        var results = await Burst(200, i => Api.Pay(students[i % 20], i % 2 == 0 ? b1 : b2, 5));

        Assert.All(results, r => Assert.Equal(201, r.Code));
        Assert.Equal(200, results.Select(r => r["receiptNo"].GetString()).Distinct().Count());
        await AssertReceiptsGapFree(b1, 100);
        await AssertReceiptsGapFree(b2, 100);
        foreach (var s in students) Assert.Equal(50, (await Api.Student(s)).Int("totalPaid"));
    }

    [Fact]
    public async Task Two_hundred_parallel_requests_with_the_same_idempotency_key_make_one_payment()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(10000));
        var key = Guid.NewGuid().ToString();

        var results = await Burst(200, _ => Api.Pay(s, b, 250, key: key));

        Assert.All(results, r => Assert.True(r.Code is 200 or 201));
        Assert.Equal(1, results.Count(r => r.Code == 201));
        Assert.Single(results.Select(r => r.Id("paymentId")).Distinct());
        Assert.Equal(250, (await Api.Student(s)).Int("totalPaid"));
        await AssertReceiptsGapFree(b, 1);
    }

    [Fact]
    public async Task Parallel_reverses_of_one_payment_succeed_exactly_once()
    {
        var b = await Api.NewBranch();
        var s = await Api.Admit(b, await Api.NewProgram(10000));
        var pid = (await Api.Pay(s, b, 4000)).Id("paymentId");

        var results = await Burst(50, i => Api.Reverse(pid, $"race {i}"));

        Assert.Equal(1, results.Count(r => r.Code == 201));
        Assert.Equal(49, results.Count(r => r.Code == 409));
        Assert.Equal(0, (await Api.Student(s)).Int("totalPaid"));
    }

    [Fact]
    public async Task Payments_and_reversals_mixed_across_branches_never_deadlock_or_corrupt_totals()
    {
        var b1 = await Api.NewBranch();
        var b2 = await Api.NewBranch();
        var prog = await Api.NewProgram(2000);
        var students = new List<Guid>();
        var payable = 2000;
        for (var i = 0; i < 8; i++) students.Add(await Api.Admit(b1, prog));

        // প্রতি student-এ ৫টা ১০০-টাকার payment আগে থেকে
        var existing = new List<Guid>();
        foreach (var s in students)
            for (var k = 0; k < 5; k++) existing.Add((await Api.Pay(s, k % 2 == 0 ? b1 : b2, 100)).Id("paymentId"));

        // এখন একসাথে: প্রতিটা পুরনো payment-এ ২টা reverse চেষ্টা + নতুন ১৬০টা payment (কিছু due-র বেশি হতে চাইবে)
        var tasks = new List<Task<Resp>>();
        foreach (var pid in existing) { tasks.Add(Task.Run(() => Api.Reverse(pid, "a"))); tasks.Add(Task.Run(() => Api.Reverse(pid, "b"))); }
        for (var i = 0; i < 160; i++)
        {
            var s = students[i % 8];
            var br = i % 2 == 0 ? b1 : b2;
            tasks.Add(Task.Run(() => Api.Pay(s, br, 150)));
        }
        var results = await Task.WhenAll(tasks);

        // deadlock/5xx নেই; শুধু প্রত্যাশিত status
        Assert.All(results, r => Assert.True(r.Code is 200 or 201 or 409 or 422, $"অপ্রত্যাশিত {r.Code}"));
        // প্রতি পুরনো payment ঠিক একবার reverse
        var reverseResults = results.Take(existing.Count * 2).ToArray();
        Assert.Equal(existing.Count, reverseResults.Count(r => r.Code == 201));
        Assert.Equal(existing.Count, reverseResults.Count(r => r.Code == 409));

        foreach (var s in students)
        {
            var st = await Api.Student(s);
            var paid = st.Int("totalPaid");
            Assert.InRange(paid, 0, payable);
            Assert.Equal(payable - paid, st.Int("due"));
            var live = st["payments"].EnumerateArray().Where(p => p.GetProperty("reversedAt").ValueKind == System.Text.Json.JsonValueKind.Null)
                .Sum(p => p.GetProperty("amount").GetInt32());
            Assert.Equal(live, paid); // totalPaid = reverse না হওয়া payment-এর যোগফল
        }

        // receipt: প্রতি branch-এ ১..N, gap নেই (reverse ও ব্যর্থ payment কোনো নম্বর খায়নি)
        foreach (var b in new[] { b1, b2 })
        {
            var n = await app.ScalarAsync<long>("SELECT count(*) FROM tblPayment WHERE BranchId = @b", ("b", b.Id));
            await AssertReceiptsGapFree(b, (int)n);
        }
    }
}
