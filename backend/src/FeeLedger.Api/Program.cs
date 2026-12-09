using Dapper;
using FeeLedger.Api.Features.Branches;
using FeeLedger.Api.Infrastructure;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Backend ডিফল্টে http://localhost:8080-এ চলে; ASPNETCORE_URLS দিলে সেটা চলে
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
    builder.WebHost.UseUrls("http://localhost:8080");

var pgConnectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("ConnectionStrings__Postgres সেট করা নেই।");

builder.Services.AddSingleton(new NpgsqlDataSourceBuilder(pgConnectionString).Build());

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

app.Run();

// integration test-এর জন্য
public partial class Program { }
