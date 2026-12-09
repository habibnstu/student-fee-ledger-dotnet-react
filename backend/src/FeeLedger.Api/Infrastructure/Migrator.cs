using DbUp;
using Npgsql;

namespace FeeLedger.Api.Infrastructure;

/// <summary>
/// Startup-এ embedded SQL migration চালায়। একাধিক instance একসাথে উঠলেও
/// PostgreSQL advisory lock-এর কারণে একবারে একটাই migrate করে।
/// </summary>
public static class Migrator
{
    // সব instance-এ একই সংখ্যা, শুধু এই app-এর migration lock-এর জন্য
    private const long AdvisoryLockKey = 7_265_001;

    public static void Run(string connectionString, ILogger logger)
    {
        // DB তখনো তৈরি না হলে (যেমন docker এখনো উঠছে) কয়েকবার চেষ্টা করি
        const int maxAttempts = 30;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Migrate(connectionString, logger);
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                logger.LogWarning("Database-এ যুক্ত হওয়া যায়নি (চেষ্টা {Attempt}/{Max}): {Message}", attempt, maxAttempts, ex.Message);
                Thread.Sleep(2000);
            }
        }
    }

    private static void Migrate(string connectionString, ILogger logger)
    {
        using var lockConn = new NpgsqlConnection(connectionString);
        lockConn.Open();

        using (var cmd = new NpgsqlCommand("SELECT pg_advisory_lock(@k)", lockConn))
        {
            cmd.Parameters.AddWithValue("k", AdvisoryLockKey);
            cmd.ExecuteNonQuery();
        }

        try
        {
            var upgrader = DeployChanges.To
                .PostgresqlDatabase(connectionString)
                .WithScriptsEmbeddedInAssembly(typeof(Migrator).Assembly, name => name.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
                .WithTransactionPerScript()
                .LogToConsole()
                .Build();

            var result = upgrader.PerformUpgrade();
            if (!result.Successful)
                throw new InvalidOperationException("Database migration ব্যর্থ হয়েছে।", result.Error);

            logger.LogInformation("Database migration শেষ।");
        }
        finally
        {
            using var unlock = new NpgsqlCommand("SELECT pg_advisory_unlock(@k)", lockConn);
            unlock.Parameters.AddWithValue("k", AdvisoryLockKey);
            unlock.ExecuteNonQuery();
        }
    }
}
