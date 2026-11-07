namespace Api.Common;

/// <summary>Skips a GET endpoint in <c>GetEndpointsTests</c> (no snapshot), e.g. a response that differs per run;
/// it has no effect at run time.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TestIgnoreAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;
}
