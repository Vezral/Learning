using Dapper;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Heartbeat.IntegrationTests.Functions;

public class WriteHeartbeatTests(SqlServerFixture sql)
{
    [Fact]
    public async Task RunWritesOneHeartbeat()
    {
        var connectionString = sql.CreateMigratedDatabase();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Database"] = connectionString })
            .Build();
        var function = new WriteHeartbeat(new HeartbeatWriter(configuration), NullLogger<WriteHeartbeat>.Instance);

        await function.Run(new TimerInfo(), TestContext.Current.CancellationToken);

        await using var connection = new SqlConnection(connectionString);
        var createdDates = await connection.QueryAsync<DateTimeOffset>(new CommandDefinition(
            "SELECT CreatedDate FROM dbo.Heartbeat;",
            cancellationToken: TestContext.Current.CancellationToken));
        // The database sets the date; a minute allows for the container's clock.
        createdDates.ShouldHaveSingleItem().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }
}
