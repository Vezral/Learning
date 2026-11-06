using DbUp;
using DbUp.Engine;

namespace Migrations;

/// <summary>Applies Schema/*.sql once each, in name order (journal dbo.SchemaVersions); the tests use it too.</summary>
public static class SchemaMigrator
{
    public static DatabaseUpgradeResult Upgrade(string connectionString) => DeployChanges.To
        .SqlDatabase(connectionString)
        .WithScriptsEmbeddedInAssembly(typeof(SchemaMigrator).Assembly, name => name.Contains(".Schema."))
        .WithTransactionPerScript()
        .LogToConsole()
        .Build()
        .PerformUpgrade();
}
