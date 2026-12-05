using System.Reflection;

namespace Hacek.Api.Infrastructure.Endpoints;

public static class EndpointDiscovery
{
    private static readonly MethodInfo MapOne =
        typeof(EndpointDiscovery).GetMethod(nameof(Map), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <summary>Maps every <see cref="IEndpoint"/> in the API assembly (deterministic order).</summary>
    public static IEndpointRouteBuilder MapFeatures(this IEndpointRouteBuilder app)
    {
        var endpoints = typeof(EndpointDiscovery).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false }
                        && t.IsAssignableTo(typeof(IEndpoint)))
            .OrderBy(t => t.FullName, StringComparer.Ordinal);

        foreach (var type in endpoints)
            MapOne.MakeGenericMethod(type).Invoke(null, BindingFlags.DoNotWrapExceptions, null, [app], null);

        return app;
    }

    private static void Map<T>(IEndpointRouteBuilder app) where T : IEndpoint => T.MapEndpoint(app);
}
