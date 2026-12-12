using Azure.Messaging.ServiceBus;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Heartbeat.IntegrationTests.Functions;

public class WriteQueuedHeartbeatTests(SqlServerFixture sql)
{
    [Fact]
    public async Task RunWritesOneHeartbeat()
    {
        var connectionString = sql.CreateMigratedDatabase();
        // Serialized as the API sends it (BinaryData's default JSON options).
        var message = ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: BinaryData.FromObjectAsJson(new HeartbeatRequest(DateTimeOffset.UtcNow)),
            messageId: Guid.NewGuid().ToString(),
            deliveryCount: 1);

        await CreateFunction(connectionString).Run(message, TestContext.Current.CancellationToken);

        var createdDates = await ReadCreatedDatesAsync(connectionString);
        // The database sets the date; a minute allows for the container's clock.
        createdDates.ShouldHaveSingleItem().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task RunRejectsNullBodyWithoutWriting()
    {
        var connectionString = sql.CreateMigratedDatabase();
        var message = ServiceBusModelFactory.ServiceBusReceivedMessage(body: BinaryData.FromString("null"));

        // Thrown, so the host abandons the message: redelivered, then dead-lettered.
        await Should.ThrowAsync<InvalidOperationException>(
            CreateFunction(connectionString).Run(message, TestContext.Current.CancellationToken));

        (await ReadCreatedDatesAsync(connectionString)).ShouldBeEmpty();
    }

    private static WriteQueuedHeartbeat CreateFunction(string connectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Database"] = connectionString })
            .Build();
        return new WriteQueuedHeartbeat(new HeartbeatWriter(configuration), NullLogger<WriteQueuedHeartbeat>.Instance);
    }

    private static async Task<IEnumerable<DateTimeOffset>> ReadCreatedDatesAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QueryAsync<DateTimeOffset>(new CommandDefinition(
            "SELECT CreatedDate FROM dbo.Heartbeat;",
            cancellationToken: TestContext.Current.CancellationToken));
    }
}
