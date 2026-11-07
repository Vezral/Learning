using System.Reflection;
using System.Runtime.CompilerServices;
using Api.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Sdk;

namespace Api.IntegrationTests.Fixtures;

/// <summary>A GET endpoint as theory data; serializable, so each endpoint is its own test case.</summary>
public sealed class GetEndpoint : IXunitSerializable
{
    /// <summary>"&lt;endpoints class&gt;.&lt;WithName&gt;", so names only need to be unique per feature.</summary>
    public string Name { get; private set; } = "";

    public string Route { get; private set; } = "";

    public static IEnumerable<RouteEndpoint> All(IServiceProvider services) =>
        services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>() is { } methods
                && methods.HttpMethods.Contains("GET"));

    public static GetEndpoint From(RouteEndpoint endpoint) => new()
    {
        Name = NameOf(endpoint),
        Route = endpoint.RoutePattern.RawText ?? "",
    };

    /// <summary>This endpoint in the app behind <paramref name="services"/>.</summary>
    public RouteEndpoint Find(IServiceProvider services) => All(services).Single(endpoint => NameOf(endpoint) == Name);

    public void Deserialize(IXunitSerializationInfo info)
    {
        Name = info.GetValue<string>(nameof(Name))!;
        Route = info.GetValue<string>(nameof(Route))!;
    }

    public void Serialize(IXunitSerializationInfo info)
    {
        info.AddValue(nameof(Name), Name);
        info.AddValue(nameof(Route), Route);
    }

    public override string ToString() => $"{Name} ({Route})";

    // Unnamed shows its display name.
    public static string NameOf(Endpoint endpoint) =>
        $"{EndpointsClass(endpoint.Metadata.GetMetadata<MethodInfo>()?.DeclaringType)?.Name}."
        + (endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName ?? endpoint.DisplayName);

    // A lambda handler is declared in a compiler-generated class (<>c) nested in the endpoints class.
    private static Type? EndpointsClass(Type? type) =>
        type?.IsDefined(typeof(CompilerGeneratedAttribute)) == true ? EndpointsClass(type.DeclaringType) : type;
}

/// <summary>Every GET endpoint, read at discovery from the app without a database.</summary>
public sealed class GetEndpoints : TheoryData<GetEndpoint>
{
    public GetEndpoints()
    {
        // Never opened: Program only requires the setting.
        using var factory = new WebApplicationFactory<Program>();
        using var app = factory.WithWebHostBuilder(builder => builder
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:Database", "Server=unused"));

        foreach (var endpoint in GetEndpoint.All(app.Services).OrderBy(GetEndpoint.NameOf, StringComparer.Ordinal))
        {
            Add(new TheoryDataRow<GetEndpoint>(GetEndpoint.From(endpoint))
            {
                Skip = endpoint.Metadata.GetMetadata<TestIgnoreAttribute>()?.Reason,
            });
        }
    }
}
