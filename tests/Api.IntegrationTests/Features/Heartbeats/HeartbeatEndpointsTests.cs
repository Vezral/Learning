using System.Net;
using System.Net.Http.Json;
using Azure.Messaging.ServiceBus;

namespace Api.IntegrationTests.Features.Heartbeats;

public class HeartbeatEndpointsTests(ServiceBusApiFactory factory) : IClassFixture<ServiceBusApiFactory>
{
    [Fact]
    public async Task RequestSendsHeartbeatRequest()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var client = factory.CreateClient();

        var response = await client.PostAsync("/heartbeats", content: null, cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var accepted = (await response.Content.ReadFromJsonAsync<AcceptedResponse>(cancellationToken)).ShouldNotBeNull();

        await using var serviceBus = new ServiceBusClient(factory.ServiceBusConnectionString);
        await using var receiver = serviceBus.CreateReceiver("heartbeats");
        var message = (await receiver.ReceiveMessageAsync(TimeSpan.FromSeconds(10), cancellationToken))
            .ShouldNotBeNull();
        await receiver.CompleteMessageAsync(message, cancellationToken);

        message.MessageId.ShouldBe(accepted.MessageId);
        message.ContentType.ShouldBe("application/json");
        // Read as the function reads it (BinaryData's default JSON options), so a format mismatch fails here.
        message.Body.ToObjectFromJson<RequestedBody>().ShouldNotBeNull()
            .RequestedAt.ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    private sealed record AcceptedResponse(string MessageId);

    // The heartbeat function's message contract (src/Functions/Heartbeat), as it reads the body.
    private sealed record RequestedBody(DateTimeOffset RequestedAt);
}
