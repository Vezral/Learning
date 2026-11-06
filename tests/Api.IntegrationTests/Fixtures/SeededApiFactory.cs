using Microsoft.Data.SqlClient;

namespace Api.IntegrationTests.Fixtures;

/// <summary>An <see cref="ApiFactory"/> whose database holds only the fixed rows of Seed.sql.</summary>
public class SeededApiFactory(SqlServerFixture sql) : ApiFactory(sql)
{
    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await ResetDatabaseAsync();

        var cancellationToken = TestContext.Current.CancellationToken;
        var seed = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Seed.sql"), cancellationToken);
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(seed, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
