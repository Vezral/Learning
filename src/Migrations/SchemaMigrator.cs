using DbUp;
using DbUp.Engine;

namespace Migrations;

/// <summary>Applies Schema/*.sql once each, in name order (journal dbo.SchemaVersions); the tests use it too.</summary>
public static class SchemaMigrator
{
    public static DatabaseUpgradeResult Upgrade(string connectionString) => Build(connectionString).PerformUpgrade();

    /// <summary>True if no schema script has run yet: a database created from scratch.</summary>
    public static bool IsNew(string connectionString) => Build(connectionString).GetExecutedScripts().Count == 0;

    private static UpgradeEngine Build(string connectionString) => DeployChanges.To
        .SqlDatabase(connectionString)
        .WithScriptsEmbeddedInAssembly(typeof(SchemaMigrator).Assembly, name => name.Contains(".Schema."))
        .WithTransactionPerScript()
        .LogToConsole()
        .Build();
}
