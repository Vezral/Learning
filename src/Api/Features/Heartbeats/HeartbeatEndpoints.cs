using Api.Common;
using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Features.Heartbeats;

public record HeartbeatRequest(DateTimeOffset RequestedAt);
public record HeartbeatAccepted(string MessageId);

public class HeartbeatEndpoints : IEndpoints
{
    public void Map(IEndpointRouteBuilder app)
    {
        var heartbeats = app.MapGroup("/heartbeats").WithTags("Heartbeats");

        heartbeats.MapPost("/", Request).WithName("RequestHeartbeat");
    }

    private static async Task<Accepted<HeartbeatAccepted>> Request(
        ServiceBusSender sender, CancellationToken cancellationToken)
    {
        var data = new HeartbeatRequest(DateTimeOffset.UtcNow);
        var message = new ServiceBusMessage()
        {
            Body = BinaryData.FromObjectAsJson(data),
            ContentType = "application/json",
            MessageId = Guid.NewGuid().ToString(),
        };

        await sender.SendMessageAsync(message, cancellationToken);

        return TypedResults.Accepted((string?)null, new HeartbeatAccepted(message.MessageId));
    }
}
