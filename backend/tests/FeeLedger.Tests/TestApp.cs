using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace FeeLedger.Tests;

/// <summary>
/// সব test একই fixture ও একই test database ব্যবহার করে, এবং একটার পর একটা চলে (একই collection)।
/// প্রতিটা test নিজের নতুন branch/program/student বানায়, তাই একে অপরের data-য় হাত দেয় না।
/// Database আলাদা (feeledger_test), সাধারণ feeledger database-এ হাত পড়ে না।
/// </summary>
public sealed class TestApp : IAsyncLifetime
{
    // Postgres-এ admin হিসেবে যুক্ত হয়ে test database বানানোর জন্য। docker-compose-এর ডিফল্ট।
    private static readonly string AdminCs =
        Environment.GetEnvironmentVariable("TEST_POSTGRES_ADMIN")
        ?? "Host=localhost;Port=5433;Database=postgres;Username=postgres;Password=postgres";

    private const string TestDb = "feeledger_test";

    private WebApplicationFactory<Program> _factory = null!;
    public string ConnectionString { get; private set; } = "";
    public Api Api { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var admin = new NpgsqlConnectionStringBuilder(AdminCs);
        await using (var conn = new NpgsqlConnection(AdminCs))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DROP DATABASE IF EXISTS {TestDb} WITH (FORCE)";
            await cmd.ExecuteNonQueryAsync();
            cmd.CommandText = $"CREATE DATABASE {TestDb}";
            await cmd.ExecuteNonQueryAsync();
        }

        admin.Database = TestDb;
        ConnectionString = admin.ConnectionString;

        // Program.cs connection string শুরুতেই পড়ে, তাই environment variable দিয়েই দিতে হয়
        Environment.SetEnvironmentVariable("ConnectionStrings__Postgres", ConnectionString);
        // Redis চালু না থাকলেও test চলে (app Redis ছাড়াই চলে)। Redis-ডাউন test আলাদা।
        Environment.SetEnvironmentVariable("Redis__ConnectionString",
            Environment.GetEnvironmentVariable("TEST_REDIS") ?? "localhost:6379,abortConnect=false,connectTimeout=500");

        _factory = new WebApplicationFactory<Program>();
        Api = new Api(_factory.CreateClient());
    }

    /// <summary>Redis-এ যুক্ত হওয়া যায় না (কেউ শোনে না এমন port) — এমন app-এর client।</summary>
    public Api CreateClientWithRedisDown()
    {
        var f = _factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Redis:ConnectionString"] = "localhost:6390,abortConnect=false,connectTimeout=300,syncTimeout=300",
            })));
        return new Api(f.CreateClient());
    }

    /// <summary>API বাদ দিয়ে সরাসরি database-এ SQL চালায় (trigger/constraint পরীক্ষার জন্য)।</summary>
    public async Task<T?> ScalarAsync<T>(string sql, params (string, object)[] args)
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v);
        var r = await cmd.ExecuteScalarAsync();
        return r is null or DBNull ? default : (T)Convert.ChangeType(r, typeof(T));
    }

    public async Task ExecuteAsync(string sql, params (string, object)[] args) => await ScalarAsync<object>(sql, args);

    public Task DisposeAsync()
    {
        _factory?.Dispose();
        return Task.CompletedTask;
    }
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<TestApp> { }

public record Resp(HttpStatusCode Status, JsonElement Body, HttpResponseHeaders Headers)
{
    public int Code => (int)Status;
    public string ErrorCode => Body.GetProperty("code").GetString()!;
    public string Message => Body.GetProperty("message").GetString()!;
    public JsonElement this[string name] => Body.GetProperty(name);
    public int Int(string name) => Body.GetProperty(name).GetInt32();
    public Guid Id(string name) => Body.GetProperty(name).GetGuid();
}

public record BranchInfo(Guid Id, int No);
public record ProgramInfo(Guid Id, Guid[] CourseIds);

public class Api(HttpClient http)
{
    public async Task<Resp> Send(HttpMethod method, string url, object? body = null, string? idempotencyKey = null)
    {
        using var req = new HttpRequestMessage(method, url);
        if (body is not null) req.Content = JsonContent.Create(body);
        if (idempotencyKey is not null) req.Headers.Add("Idempotency-Key", idempotencyKey);
        using var res = await http.SendAsync(req);
        var text = await res.Content.ReadAsStringAsync();
        JsonElement el = default;
        if (text.Length > 0) el = JsonDocument.Parse(text).RootElement.Clone();
        return new Resp(res.StatusCode, el, res.Headers);
    }

    public Task<Resp> Get(string url) => Send(HttpMethod.Get, url);
    public Task<Resp> Post(string url, object? body = null, string? key = null) => Send(HttpMethod.Post, url, body, key);

    // ---------- data বানানোর সহায়ক (প্রতিবার unique নাম) ----------
    public async Task<BranchInfo> NewBranch()
    {
        var r = await Post("/branches", new { name = "B-" + Guid.NewGuid().ToString("N")[..12] });
        Assert.Equal(201, r.Code);
        return new BranchInfo(r.Id("branchId"), r.Int("branchNo"));
    }

    public async Task<ProgramInfo> NewProgram(params int[] fees)
    {
        var courses = fees.Select((f, i) => new { name = $"C{i}", fee = f }).ToArray();
        var r = await Post("/programs", new { name = "P-" + Guid.NewGuid().ToString("N")[..12], courses });
        Assert.Equal(201, r.Code);
        return new ProgramInfo(r.Id("programId"), r["courses"].EnumerateArray().Select(c => c.GetProperty("courseId").GetGuid()).ToArray());
    }

    public Task<Resp> TryAdmit(BranchInfo b, ProgramInfo p, object? discountPercent = null, int[]? courseIdx = null, string mobile = "01712345678")
    {
        var ids = (courseIdx ?? Enumerable.Range(0, p.CourseIds.Length).ToArray()).Select(i => p.CourseIds[i]).ToArray();
        return Post("/students", new { name = "S-" + Guid.NewGuid().ToString("N")[..8], mobile, branchId = b.Id, programId = p.Id, courseIds = ids, discountPercent = discountPercent ?? 0 });
    }

    public async Task<Guid> Admit(BranchInfo b, ProgramInfo p, object? discountPercent = null, int[]? courseIdx = null)
    {
        var r = await TryAdmit(b, p, discountPercent, courseIdx);
        Assert.Equal(201, r.Code);
        return r.Id("studentId");
    }

    public Task<Resp> Pay(Guid studentId, BranchInfo branch, int amount, string? receivedAt = null, string? key = null) =>
        Post($"/students/{studentId}/payments",
            receivedAt is null ? new { amount, branchId = branch.Id } : (object)new { amount, branchId = branch.Id, receivedAt },
            key ?? Guid.NewGuid().ToString());

    public Task<Resp> Reverse(Guid paymentId, string? reason = "ভুল") => Post($"/payments/{paymentId}/reversal", new { reason });

    public Task<Resp> Student(Guid id) => Get($"/students/{id}");
    public Task<Resp> Report(BranchInfo b, string date) => Get($"/branches/{b.Id}/collections?date={date}");
}
