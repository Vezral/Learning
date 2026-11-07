using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Api.Common;

namespace Api.IntegrationTests.Features;

/// <summary>One approved snapshot per GET endpoint, against the dev data (src/Migrations/DevData), so any change to a
/// GET response or to the dev data is a conscious one.</summary>
public class GetEndpointsTests(SeededApiFactory factory) : IClassFixture<SeededApiFactory>
{
    private const string SnapshotPrefix = $"{nameof(GetEndpointsTests)}.{nameof(GetMatchesSnapshot)}.";
    private const string ApprovedSuffix = ".approved.json";

    [Theory]
    [ClassData(typeof(GetEndpoints))]
    public async Task GetMatchesSnapshot(GetEndpoint endpoint)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var url = TestUrl.Create(factory.Services, endpoint.Find(factory.Services));

        var response = await factory.CreateClient().GetAsync(url, cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, url);
        var json = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken);
        JsonSnapshot.Format(json)
            .ShouldMatchApproved(builder => JsonSnapshot.Configure(builder.WithDiscriminator(endpoint.Name)));
    }

    [Fact]
    public void NoUnusedSnapshots()
    {
        var expected = GetEndpoint.All(factory.Services)
            .Where(endpoint => endpoint.Metadata.GetMetadata<TestIgnoreAttribute>() is null)
            .Select(endpoint => $"{SnapshotPrefix}{GetEndpoint.NameOf(endpoint)}{ApprovedSuffix}");

        var approved = Directory
            .GetFiles(Path.Combine(ThisDirectory(), "Snapshots"), $"{SnapshotPrefix}*{ApprovedSuffix}")
            .Select(Path.GetFileName);

        approved.Except(expected).ShouldBeEmpty();
    }

    private static string ThisDirectory([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
