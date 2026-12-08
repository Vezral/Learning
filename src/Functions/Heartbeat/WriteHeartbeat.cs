using Dapper;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Heartbeat;

public class WriteHeartbeat(IConfiguration configuration, ILogger<WriteHeartbeat> logger)
{
    [Function(nameof(WriteHeartbeat))]
    [FixedDelayRetry(5, "00:00:20")] // Covers a paused database resuming (error 40613, up to about a minute)
    public async Task Run([TimerTrigger("%HeartbeatSchedule%")] TimerInfo timer, CancellationToken cancellationToken)
    {
        var connectionString = configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Set ConnectionStrings:Database.");

        await using var connection = new SqlConnection(connectionString);

        var id = await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
            "INSERT INTO dbo.Heartbeat OUTPUT INSERTED.Id DEFAULT VALUES;",
            cancellationToken: cancellationToken));

        logger.LogInformation("Wrote heartbeat {HeartbeatId}", id);

        if (timer.IsPastDue)
        {
            logger.LogWarning("Running late: a scheduled run was missed");
        }
    }
}
