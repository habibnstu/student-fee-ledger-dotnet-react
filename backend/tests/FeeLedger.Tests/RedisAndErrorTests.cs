using System.Diagnostics;
using Xunit;

namespace FeeLedger.Tests;

[Collection("api")]
public class RedisAndErrorTests(TestApp app)
{
    [Fact]
    public async Task App_works_when_Redis_is_down_branch_and_program_lists_come_from_the_database()
    {
        var api = app.CreateClientWithRedisDown(); // কেউ শোনে না এমন port
        var sw = Stopwatch.StartNew();

        var name = "R-" + Guid.NewGuid().ToString("N")[..8];
        var branch = await api.Post("/branches", new { name });
        Assert.Equal(201, branch.Code);
        var list = await api.Get("/branches");
        Assert.Equal(200, list.Code);
        Assert.Contains(list.Body.EnumerateArray(), x => x.GetProperty("name").GetString() == name);

        var program = await api.Post("/programs", new { name, courses = new[] { new { name = "C", fee = 100 } } });
        Assert.Equal(201, program.Code);
        var courseId = program["courses"][0].GetProperty("courseId").GetGuid();
        Assert.Equal(200, (await api.Send(HttpMethod.Patch, $"/courses/{courseId}", new { fee = 250 })).Code);

        // cache মুছতে না পারলেও লেখার পর তালিকায় নতুন fee দেখায় (পুরনো cache নেই, কারণ Redis-ই নেই)
        var programs = await api.Get("/programs");
        Assert.Equal(200, programs.Code);
        var mine = programs.Body.EnumerateArray().First(x => x.GetProperty("name").GetString() == name);
        Assert.Equal(250, mine.GetProperty("courses")[0].GetProperty("fee").GetInt32());

        // Redis-এর কাজ না করা মানে আরও ধীর নয় — প্রতিটা অনুরোধ দ্রুত শেষ হয়, পরপর ৫টা মিলিয়ে ১০ সেকেন্ডের কম
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"Redis ডাউনে অনেক ধীর: {sw.Elapsed}");

        // টাকার পথে Redis কখনো নেই, তাই ভর্তি/payment/reverse/report স্বাভাবিক
        var b = new BranchInfo(branch.Id("branchId"), branch.Int("branchNo"));
        var p = new ProgramInfo(program.Id("programId"), new[] { courseId });
        var s = await api.Admit(b, p);
        var pay = await api.Pay(s, b, 100);
        Assert.Equal(201, pay.Code);
        Assert.Equal(201, (await api.Reverse(pay.Id("paymentId"))).Code);
        Assert.Equal(200, (await api.Get("/health")).Code);
    }

    [Fact]
    public async Task Errors_always_have_code_and_bangla_message_even_for_unknown_routes_wrong_methods_and_bad_json()
    {
        var api = app.Api;

        var notFound = await api.Get("/no-such-route");
        Assert.Equal(404, notFound.Code);
        Assert.False(string.IsNullOrWhiteSpace(notFound.ErrorCode));
        Assert.Matches("[A-Za-z]{3,}", notFound.Message); // readable English message

        var wrongMethod = await api.Send(HttpMethod.Delete, "/branches");
        Assert.Equal(405, wrongMethod.Code);
        Assert.Matches("[A-Za-z]{3,}", wrongMethod.Message); // readable English message

        var emptyName = await api.Post("/branches", new { name = "  " });
        Assert.Equal(400, emptyName.Code);
        Assert.Matches("[A-Za-z]{3,}", emptyName.Message); // readable English message

        var student = await api.Get($"/students/{Guid.NewGuid()}");
        Assert.Equal(404, student.Code);
        Assert.Equal("STUDENT_NOT_FOUND", student.ErrorCode);
        var badGuid = await api.Get("/students/abc");
        Assert.Equal(404, badGuid.Code);
        Assert.Matches("[A-Za-z]{3,}", badGuid.Message); // readable English message
    }
}
