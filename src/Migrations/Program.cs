using DbUp;
using DbUp.Engine;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Migrations;

// Applies Schema/*.sql once each (journaled in dbo.SchemaVersions), then DevData/*.sql into a new database (local
// only), then the database users (DatabaseUsers) on every run. With ExportDevData=<folder>, exports the data instead.

var config = new ConfigurationBuilder()
    .AddUserSecrets<Program>(optional: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args)
    .Build();

var connectionString = config.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Database.");
var exportDevData = config["ExportDevData"];

// Local only: Terraform creates the Azure databases.
if (config.GetValue<bool>("EnsureDatabase"))
{
    EnsureDatabase.For.SqlDatabase(connectionString);
}

await WaitForDatabaseAsync(connectionString);

if (!string.IsNullOrEmpty(exportDevData))
{
    await DevData.ExportAsync(connectionString, exportDevData, CancellationToken.None);
    return 0;
}

// Checked before the upgrade, which journals the schema scripts.
var isNew = SchemaMigrator.IsNew(connectionString);
if (!Succeeded(SchemaMigrator.Upgrade(connectionString)))
{
    return 1;
}

// Local only (compose.yaml), and only into a new database, so it never overwrites local changes.
if (config.GetValue<bool>("LoadDevData"))
{
    if (isNew)
    {
        await DevData.LoadAsync(connectionString, CancellationToken.None);
    }
    else
    {
        Console.WriteLine("Not a new database: skipping dev data (`just docker-reset-db` starts from scratch).");
    }
}

return DatabaseUsers.Apply(connectionString, config) ? 0 : 1;

static bool Succeeded(DatabaseUpgradeResult result)
{
    if (!result.Successful)
    {
        Console.Error.WriteLine($"Failed in {result.ErrorScript?.Name}: {result.Error}");
    }

    return result.Successful;
}

// Waits for a paused serverless database to resume (error 40613, up to a minute) or a local container to start.
static async Task WaitForDatabaseAsync(string connectionString)
{
    const int attempts = 12;
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            return;
        }
        catch (SqlException e) when (attempt < attempts)
        {
            Console.WriteLine($"Database not available yet ({e.Number}: {e.Message}); retrying in 10 s.");
            await Task.Delay(TimeSpan.FromSeconds(10));
        }
    }
}
