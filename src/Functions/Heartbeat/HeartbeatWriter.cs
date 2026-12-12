using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Heartbeat;

public class HeartbeatWriter(IConfiguration configuration) : IHeartbeatWriter
{
    public async Task<Guid> WriteAsync(CancellationToken cancellationToken)
    {
        var connectionString = configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Set ConnectionStrings:Database.");

        await using var connection = new SqlConnection(connectionString);

        var id = await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
            "INSERT INTO dbo.Heartbeat OUTPUT INSERTED.Id DEFAULT VALUES;",
            cancellationToken: cancellationToken));

        return id;
    }
}
