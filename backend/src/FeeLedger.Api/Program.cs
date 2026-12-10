using Dapper;
using FeeLedger.Api.Features.Branches;
using FeeLedger.Api.Features.Payments;
using FeeLedger.Api.Features.Programs;
using FeeLedger.Api.Features.Reports;
using FeeLedger.Api.Features.Students;
using FeeLedger.Api.Infrastructure;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Backend ডিফল্টে http://localhost:8080-এ চলে; ASPNETCORE_URLS দিলে সেটা চলে
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
    builder.WebHost.UseUrls("http://localhost:8080");

var pgConnectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("ConnectionStrings__Postgres সেট করা নেই।");

// Connection pool: ঘোষণা না থাকলে প্রতি instance-এ সর্বোচ্চ ৩০টা connection।
// Npgsql-এর ডিফল্ট ১০০, আর Postgres-এর max_connections-ও ডিফল্টে ১০০। অনেক request একই student-এর lock-এর জন্য
// অপেক্ষা করার সময় connection ধরে রাখে, তাই ডিফল্টে pool Postgres-কে ছাড়িয়ে যায় ("too many clients")।
// ছোট pool-এ বাড়তি request pool-এই লাইনে দাঁড়ায়। একাধিক instance চালালে: instance সংখ্যা × এই সংখ্যা < max_connections।
// connection string-এ "Maximum Pool Size=…" দিলে সেটাই চলে।
var dataSourceCs = new NpgsqlConnectionStringBuilder(pgConnectionString);
if (!System.Text.RegularExpressions.Regex.IsMatch(pgConnectionString, @"max(imum)?\s*pool\s*size", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
    dataSourceCs.MaxPoolSize = 30;
if (!System.Text.RegularExpressions.Regex.IsMatch(pgConnectionString, @"(^|;)\s*timeout\s*=", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
    dataSourceCs.Timeout = 30; // pool-এ জায়গার জন্য সর্বোচ্চ কত সেকেন্ড অপেক্ষা
builder.Services.AddSingleton(new NpgsqlDataSourceBuilder(dataSourceCs.ConnectionString).Build());
builder.Services.AddSingleton<ICacheService, RedisCacheService>();

// CORS: frontend যে origin থেকে চলে সেগুলো (কমা দিয়ে আলাদা), ডিফল্ট Vite dev server
var corsOrigins = (builder.Configuration["Cors:Origins"] ?? "http://localhost:5173")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(corsOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

Migrator.Run(pgConnectionString, app.Logger);

// Redis-এর সংযোগ startup-এই সেরে রাখি, নইলে Redis বন্ধ থাকলে প্রথম request কয়েক সেকেন্ড আটকে থাকে
app.Services.GetRequiredService<ICacheService>().Warmup();

app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/health", async (NpgsqlDataSource db) =>
{
    try
    {
        await using var conn = await db.OpenConnectionAsync();
        await conn.ExecuteScalarAsync<int>("SELECT 1");
        return Results.Ok(new { status = "ok", database = "ok" });
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "health check ব্যর্থ");
        throw new AppException(503, "DB_UNAVAILABLE", "Database-এর সাথে যোগাযোগ করা যাচ্ছে না।");
    }
}).WithTags("Health");

app.MapBranchEndpoints();
app.MapProgramEndpoints();
app.MapStudentEndpoints();
app.MapPaymentEndpoints();
app.MapReversalEndpoints();
app.MapCollectionEndpoints();
app.MapDueEndpoints();

app.Run();

// integration test-এর জন্য
public partial class Program { }
