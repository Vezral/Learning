using Azure.Messaging.ServiceBus;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Heartbeat;

public record HeartbeatRequest(DateTimeOffset RequestedAt);

public class WriteQueuedHeartbeat(IHeartbeatWriter heartbeatWriter, ILogger<WriteQueuedHeartbeat> logger)
{
    [Function(nameof(WriteQueuedHeartbeat))]
    public async Task Run(
        [ServiceBusTrigger("%HeartbeatQueue%", Connection = "ServiceBus")]
        ServiceBusReceivedMessage message,
        CancellationToken cancellationToken)
    {
        var data = message.Body.ToObjectFromJson<HeartbeatRequest>()
            ?? throw new InvalidOperationException("Message body is null.");

        var id = await heartbeatWriter.WriteAsync(cancellationToken);

        logger.LogInformation(
            "Wrote heartbeat {HeartbeatId} for message {MessageId} (requested {RequestedAt}, delivery {DeliveryCount})",
            id,
            message.MessageId,
            data.RequestedAt,
            message.DeliveryCount
        );
    }
}
