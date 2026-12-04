namespace Hacek.Api.Infrastructure.Endpoints;

/// <summary>One use case = one class that maps its own route. Implementations are never instantiated
/// (they are <c>sealed class</c>, not <c>static class</c>, only because static classes can't implement
/// interfaces); <see cref="EndpointDiscovery.MapFeatures"/> finds them by reflection.</summary>
public interface IEndpoint
{
    static abstract void MapEndpoint(IEndpointRouteBuilder app);
}
