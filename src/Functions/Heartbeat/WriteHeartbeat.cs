using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Heartbeat;

public class WriteHeartbeat(IHeartbeatWriter heartbeatWriter, ILogger<WriteHeartbeat> logger)
{
    [Function(nameof(WriteHeartbeat))]
    [FixedDelayRetry(5, "00:00:20")] // Covers a paused database resuming (error 40613, up to about a minute)
    public async Task Run([TimerTrigger("%HeartbeatSchedule%")] TimerInfo timer, CancellationToken cancellationToken)
    {
        var id = await heartbeatWriter.WriteAsync(cancellationToken);

        logger.LogInformation("Wrote heartbeat {HeartbeatId}", id);

        if (timer.IsPastDue)
        {
            logger.LogWarning("Running late: a scheduled run was missed");
        }
    }
}
