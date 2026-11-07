using Api.Common;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Fixtures;

/// <summary>A GET endpoint's URL from its <see cref="TestRouteValueAttribute"/>s and
/// <see cref="TestQueryValueAttribute"/>s; every route parameter needs one.</summary>
public static class TestUrl
{
    public static string Create(IServiceProvider services, RouteEndpoint endpoint)
    {
        var pattern = endpoint.RoutePattern;
        var routeValues = endpoint.Metadata.GetOrderedMetadata<TestRouteValueAttribute>();
        var queryValues = endpoint.Metadata.GetOrderedMetadata<TestQueryValueAttribute>();

        var duplicates = routeValues.Concat<TestValueAttribute>(queryValues)
            .GroupBy(value => value.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key);
        Check(endpoint, duplicates, "has more than one test value for");

        var missing = pattern.Parameters.Select(p => p.Name)
            .Where(name => !routeValues.Any(value => Is(value, name)));
        var unknown = routeValues.Where(value => !pattern.Parameters.Any(p => Is(value, p.Name))).Select(v => v.Name)
            .Concat(queryValues.Where(value => pattern.Parameters.Any(p => Is(value, p.Name))).Select(v => v.Name));
        Check(endpoint, missing, "has no test value for route parameter");
        Check(endpoint, unknown, "has a test value that isn't a route parameter (or a query value that is)");

        // Values that aren't route parameters become the query string.
        var values = new RouteValueDictionary();
        foreach (var value in routeValues.Concat<TestValueAttribute>(queryValues))
        {
            values.Add(value.Name, value.Value);
        }

        return services.GetRequiredService<TemplateBinderFactory>().Create(pattern).BindValues(values)
            ?? throw new InvalidOperationException(
                $"{endpoint.DisplayName}: its test values don't match {pattern.RawText} (constraints?).");
    }

    private static bool Is(TestValueAttribute value, string name) =>
        value.Name.Equals(name, StringComparison.OrdinalIgnoreCase);

    private static void Check(RouteEndpoint endpoint, IEnumerable<string> names, string problem)
    {
        if (names.ToList() is { Count: > 0 } list)
        {
            throw new InvalidOperationException($"{endpoint.DisplayName} {problem}: {string.Join(", ", list)}.");
        }
    }
}
