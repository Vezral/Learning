using DbUp;
using Microsoft.Data.SqlClient;
using Migrations;
using Testcontainers.MsSql;

namespace Testing.SqlServer;

/// <summary>One SQL Server container per test run (compose.yaml's image): each test project registers it with
/// <c>[assembly: AssemblyFixture(typeof(SqlServerFixture))]</c>, and each test class creates its own database.</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync(TestContext.Current.CancellationToken);

    /// <summary>A new, empty database (no schema); returns its connection string.</summary>
    public string CreateEmptyDatabase()
    {
        var connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = $"Learning_{Guid.NewGuid():N}",
        }.ConnectionString;
        EnsureDatabase.For.SqlDatabase(connectionString);
        return connectionString;
    }

    /// <summary>A new database with the production schema (the DbUp scripts); returns its connection string.</summary>
    public string CreateMigratedDatabase()
    {
        var connectionString = CreateEmptyDatabase();
        var result = SchemaMigrator.Upgrade(connectionString);
        result.Successful.ShouldBeTrue($"Schema migration failed: {result.Error}");
        return connectionString;
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
