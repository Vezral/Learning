using DbUp;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Migrations.IntegrationTests.Fixtures.SqlServerFixture))]

namespace Migrations.IntegrationTests.Fixtures;

/// <summary>One SQL Server container per test run (compose.yaml's image, like Api.IntegrationTests').</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync(TestContext.Current.CancellationToken);

    /// <summary>A new, empty database (no schema); returns its connection string.</summary>
    public string CreateDatabase()
    {
        var connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = $"Learning_{Guid.NewGuid():N}",
        }.ConnectionString;
        EnsureDatabase.For.SqlDatabase(connectionString);
        return connectionString;
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
