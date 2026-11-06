using DbUp;
using Microsoft.Data.SqlClient;
using Migrations;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Api.IntegrationTests.Fixtures.SqlServerFixture))]

namespace Api.IntegrationTests.Fixtures;

/// <summary>One SQL Server container per test run (compose.yaml's image); a database per test class.</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync(TestContext.Current.CancellationToken);

    /// <summary>A new database with the production schema (the DbUp scripts); returns its connection string.</summary>
    public string CreateDatabase(string name)
    {
        var connectionString =
            new SqlConnectionStringBuilder(_container.GetConnectionString()) { InitialCatalog = name }.ConnectionString;
        EnsureDatabase.For.SqlDatabase(connectionString);
        var result = SchemaMigrator.Upgrade(connectionString);
        result.Successful.ShouldBeTrue($"Schema migration failed: {result.Error}");
        return connectionString;
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
