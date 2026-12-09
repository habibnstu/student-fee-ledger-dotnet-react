using System.Text.Json;
using StackExchange.Redis;

namespace FeeLedger.Api.Infrastructure;

public interface ICacheService
{
    /// <summary>cache-এ থাকলে সেটা, নইলে factory চালিয়ে (সাধারণত DB থেকে) এনে cache করে। Redis ডাউন হলে সরাসরি factory।</summary>
    Task<T> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory);

    /// <summary>লেখার পর পুরনো cache মুছে ফেলে। Redis ডাউন হলে চুপচাপ এড়িয়ে যায় (TTL পর্যন্ত পুরনো থাকতে পারে)।</summary>
    Task RemoveAsync(params string[] keys);

    /// <summary>Redis-এ যুক্ত হওয়ার চেষ্টা আগেই সেরে রাখে (ব্যর্থ হলেও app চলে)।</summary>
    void Warmup();
}

public static class CacheKeys
{
    public const string Branches = "feeledger:branches";
    public const string Programs = "feeledger:programs";
}

/// <summary>
/// Redis ডাউন, ধীর বা কনফিগার করা না থাকলেও app চলে: প্রতিটা Redis কাজ try/catch-এ,
/// ব্যর্থ হলে DB থেকেই পড়া হয়।
/// </summary>
public sealed class RedisCacheService : ICacheService, IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ILogger<RedisCacheService> _logger;
    private readonly Lazy<ConnectionMultiplexer?> _mux;

    public RedisCacheService(IConfiguration config, ILogger<RedisCacheService> logger)
    {
        _logger = logger;
        var cs = config["Redis:ConnectionString"];
        _mux = new Lazy<ConnectionMultiplexer?>(() => Connect(cs));
    }

    private ConnectionMultiplexer? Connect(string? cs)
    {
        if (string.IsNullOrWhiteSpace(cs))
        {
            _logger.LogInformation("Redis সেট করা নেই; cache ছাড়া চলবে।");
            return null;
        }

        try
        {
            var options = ConfigurationOptions.Parse(cs);
            // Redis না থাকলে app যেন আটকে না যায়: দ্রুত হাল ছাড়ে, আর পেছনে নিজে আবার যুক্ত হওয়ার চেষ্টা করে
            options.AbortOnConnectFail = false;
            options.ConnectTimeout = 1000;
            options.SyncTimeout = 500;
            options.AsyncTimeout = 500;
            return ConnectionMultiplexer.Connect(options);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis-এ যুক্ত হওয়া যায়নি; cache ছাড়া চলবে।");
            return null;
        }
    }

    public void Warmup() => _ = _mux.Value;

    private IDatabase? Db()
    {
        var mux = _mux.Value;
        return mux is { IsConnected: true } ? mux.GetDatabase() : null;
    }

    public async Task<T> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory)
    {
        var db = Db();
        if (db is not null)
        {
            try
            {
                var cached = await db.StringGetAsync(key);
                if (cached.HasValue)
                {
                    var value = JsonSerializer.Deserialize<T>((string)cached!, Json);
                    if (value is not null) return value;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Redis থেকে পড়া যায়নি ({Key}), DB থেকে আনছি: {Message}", key, ex.Message);
            }
        }

        var fresh = await factory();

        if (db is not null)
        {
            try
            {
                await db.StringSetAsync(key, JsonSerializer.Serialize(fresh, Json), ttl);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Redis-এ লেখা যায়নি ({Key}): {Message}", key, ex.Message);
            }
        }

        return fresh;
    }

    public async Task RemoveAsync(params string[] keys)
    {
        var db = Db();
        if (db is null) return;
        try
        {
            await db.KeyDeleteAsync(keys.Select(k => (RedisKey)k).ToArray());
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Redis cache মোছা যায়নি: {Message}", ex.Message);
        }
    }

    public void Dispose()
    {
        if (_mux.IsValueCreated) _mux.Value?.Dispose();
    }
}
