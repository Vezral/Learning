using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Migrations;
using Respawn;
using Respawn.Graph;

namespace Api.IntegrationTests.Fixtures;

/// <summary>The API against a new database; as a class fixture, test classes don't see each other's rows.</summary>
public class ApiFactory(SqlServerFixture sql) : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Tables that ResetDatabaseAsync keeps: the DbUp journal, so the schema isn't migrated again.
    private static readonly Table[] _tablesToKeep =
        [.. DatabaseSchema.SystemTables.Select(name => name.Split('.')).Select(name => new Table(name[0], name[1]))];

    private Respawner? _respawner;

    protected string ConnectionString { get; private set; } = "";

    public virtual ValueTask InitializeAsync()
    {
        ConnectionString = sql.CreateDatabase($"Learning_{Guid.NewGuid():N}");
        return ValueTask.CompletedTask;
    }

    /// <summary>Deletes every row (Respawn, in foreign key order) except in the tables to keep.</summary>
    public async Task ResetDatabaseAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        _respawner ??= await Respawner.CreateAsync(
            connection, new RespawnerOptions { DbAdapter = DbAdapter.SqlServer, TablesToIgnore = _tablesToKeep });
        await _respawner.ResetAsync(connection);
    }

    // "Testing", not Development: no user secrets that could point the API at another database.
    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .UseEnvironment("Testing")
        .UseSetting("ConnectionStrings:Database", ConnectionString);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
