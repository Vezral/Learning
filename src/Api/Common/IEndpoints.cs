namespace Api.Common;

/// <summary>A feature's endpoints; <see cref="EndpointsExtensions.MapEndpoints"/> maps every implementation.</summary>
public interface IEndpoints
{
    void Map(IEndpointRouteBuilder app);
}
