using DbUp;
using DbUp.Engine;
using DbUp.Helpers;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

// Applies the SQL scripts to one database:
//   1. Schema/*.sql, each once, in name order, journaled in dbo.SchemaVersions.
//   2. Permissions/*.sql on every run (idempotent): the app identity's database user. Azure only.
// Locally it runs against the SQL Server container with a SQL login (user secrets); in Azure it is the
// caj-learning-migrate-<env>-<region> Container Apps job, signed in as its managed identity (infra/modules/environment).

var config = new ConfigurationBuilder()
    .AddUserSecrets<Program>(optional: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args)
    .Build();

var connectionString = config.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Database.");
var appIdentityName = config["AppIdentity:Name"];
var appIdentityClientId = config["AppIdentity:ClientId"];

// Local only: Terraform creates the Azure databases.
if (config.GetValue<bool>("EnsureDatabase"))
{
    EnsureDatabase.For.SqlDatabase(connectionString);
}

await WaitForDatabaseAsync(connectionString);

var schema = DeployChanges.To
    .SqlDatabase(connectionString)
    .WithScriptsEmbeddedInAssembly(typeof(Program).Assembly, name => name.Contains(".Schema."))
    .WithTransactionPerScript()
    .LogToConsole()
    .Build();

if (!Succeeded(schema.PerformUpgrade()))
{
    return 1;
}

if (string.IsNullOrEmpty(appIdentityName) || string.IsNullOrEmpty(appIdentityClientId))
{
    Console.WriteLine("AppIdentity:Name / AppIdentity:ClientId not set: skipping database users.");
    return 0;
}

var permissions = DeployChanges.To
    .SqlDatabase(connectionString)
    .WithScriptsEmbeddedInAssembly(typeof(Program).Assembly, name => name.Contains(".Permissions."))
    .JournalTo(new NullJournal())
    .WithVariable("AppIdentityName", appIdentityName)
    .WithVariable("AppIdentityClientId", appIdentityClientId)
    .LogToConsole()
    .Build();

return Succeeded(permissions.PerformUpgrade()) ? 0 : 1;

static bool Succeeded(DatabaseUpgradeResult result)
{
    if (!result.Successful)
    {
        Console.Error.WriteLine($"Failed in {result.ErrorScript?.Name}: {result.Error}");
    }

    return result.Successful;
}

// A paused serverless database resumes on the first connection, which fails (error 40613) until it is online, up to
// about a minute later. Locally this also covers a container that is still starting.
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
