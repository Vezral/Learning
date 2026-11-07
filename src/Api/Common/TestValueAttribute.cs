namespace Api.Common;

/// <summary>A value <c>GetEndpointsTests</c> puts in a GET endpoint's URL; it has no effect at run time.</summary>
public abstract class TestValueAttribute(string name, string value) : Attribute
{
    public string Name { get; } = name;

    public string Value { get; } = value;
}

/// <summary>A route parameter's value for <c>GetEndpointsTests</c>, from the dev data
/// (src/Migrations/DevData).</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class TestRouteValueAttribute(string name, string value) : TestValueAttribute(name, value);

/// <summary>A query string parameter for <c>GetEndpointsTests</c>.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class TestQueryValueAttribute(string name, string value) : TestValueAttribute(name, value);
