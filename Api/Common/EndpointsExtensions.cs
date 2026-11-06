namespace Api.Common;

public static class EndpointsExtensions
{
    /// <summary>Maps the endpoints of every <see cref="IEndpoints"/> class in this assembly.</summary>
    public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder app)
    {
        var endpointTypes = typeof(EndpointsExtensions).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && type.IsAssignableTo(typeof(IEndpoints)));

        foreach (var type in endpointTypes)
        {
            ((IEndpoints)Activator.CreateInstance(type)!).Map(app);
        }

        return app;
    }
}
