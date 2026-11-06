using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Features;

/// <summary>One approved snapshot per GET endpoint, against the fixed rows of Seed.sql, so any change to a GET
/// response is a conscious one.</summary>
public class GetEndpointsTests(SeededApiFactory factory) : IClassFixture<SeededApiFactory>
{
    // Every GET endpoint as "<endpoints class>.<WithName>", with a URL that uses the rows in Seed.sql.
    private static readonly Dictionary<string, string> _urls = new()
    {
        ["TaskEndpoints.ListTasks"] = "/tasks",
        ["TaskEndpoints.GetTask"] = "/tasks/5f1c2d3e-4b5a-7c6d-8e9f-019b7cc71000",
    };

    public static TheoryData<string, string> Urls
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var (endpoint, url) in _urls)
            {
                data.Add(endpoint, url);
            }

            return data;
        }
    }

    [Fact]
    public void EveryGetEndpointHasAUrl()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>() is { } methods
                && methods.HttpMethods.Contains("GET"));

        endpoints.Select(Key).Order().ShouldBe(_urls.Keys.Order());
    }

    [Theory]
    [MemberData(nameof(Urls))]
    public async Task GetMatchesSnapshot(string endpoint, string url)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var response = await factory.CreateClient().GetAsync(url, cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken);
        JsonSnapshot.Format(json)
            .ShouldMatchApproved(builder => JsonSnapshot.Configure(builder.WithDiscriminator(endpoint)));
    }

    // "<handler's class>.<WithName>", so two features can both name an endpoint "Get"; unnamed shows its display name.
    private static string Key(Endpoint endpoint) =>
        $"{endpoint.Metadata.GetMetadata<MethodInfo>()?.DeclaringType?.Name}."
        + (endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName ?? endpoint.DisplayName);
}
