using System.Security.Cryptography;
using System.Text;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Http;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Admin;

/// <summary>
/// X-Admin-Token check for /api/admin/*. The token is a shared secret known only to the SvelteKit
/// server (BFF). An empty Admin:Token disables the admin API (every call is 401). The comparison is
/// constant-time over SHA-256 digests, so neither content nor length leaks through timing.
/// </summary>
public static class AdminToken
{
    public const string Header = "X-Admin-Token";
    public const string PathPrefix = "/api/admin";

    public static bool Matches(string? presented, string? configured)
    {
        if (string.IsNullOrEmpty(configured) || string.IsNullOrEmpty(presented))
            return false;
        var a = SHA256.HashData(Encoding.UTF8.GetBytes(presented));
        var b = SHA256.HashData(Encoding.UTF8.GetBytes(configured));
        return CryptographicOperations.FixedTimeEquals(a, b);
    }

    public static bool IsAuthorized(HttpContext context)
    {
        var configured = context.RequestServices.GetRequiredService<IOptionsMonitor<AdminOptions>>().CurrentValue.Token;
        var headers = context.Request.Headers[Header];
        return headers.Count == 1 && Matches(headers[0], configured);
    }

    public static IResult Unauthorized() =>
        Problems.Create(StatusCodes.Status401Unauthorized, ProblemCodes.BadToken, "Chybí nebo nesedí admin token.");
}

/// <summary>Route-level guard on every admin endpoint (always active, also without <c>AddAdmin</c>).</summary>
public sealed class AdminTokenFilter : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        AdminToken.IsAuthorized(context.HttpContext) ? next(context) : ValueTask.FromResult<object?>(AdminToken.Unauthorized());
}

/// <summary>
/// Pipeline-level guard registered by <c>AddAdmin</c>: rejects /api/admin/* before routing and body
/// binding, so an unauthenticated caller can't probe validation, routes or 404s.
/// </summary>
internal sealed class AdminTokenStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            if (context.Request.Path.StartsWithSegments(AdminToken.PathPrefix, StringComparison.OrdinalIgnoreCase)
                && !AdminToken.IsAuthorized(context))
            {
                await AdminToken.Unauthorized().ExecuteAsync(context);
                return;
            }
            await nextMiddleware(context);
        });
        next(app);
    };
}

public static class AdminRoutes
{
    /// <summary>The /api/admin route group with the token guard. Every admin endpoint maps through this.</summary>
    public static RouteGroupBuilder MapAdminGroup(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(AdminToken.PathPrefix);
        group.AddEndpointFilter<AdminTokenFilter>();
        group.WithTags("Admin");
        return group;
    }
}
