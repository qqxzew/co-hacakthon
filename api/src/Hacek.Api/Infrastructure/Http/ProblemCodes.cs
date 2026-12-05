namespace Hacek.Api.Infrastructure.Http;

/// <summary>Machine codes for the contract <c>Problem.code</c> (openapi.yaml). Endpoints use these
/// constants, never string literals.</summary>
public static class ProblemCodes
{
    // Listed in openapi.yaml Problem.code.
    public const string Invalid = "invalid";
    public const string DpaRequired = "dpaRequired";
    public const string NotFound = "notFound";
    public const string BadToken = "badToken";
    public const string NotFinished = "notFinished";
    public const string Duplicate = "duplicate";
    public const string RealBrand = "realBrand";
    public const string UnknownZone = "unknownZone";
    public const string TooLarge = "tooLarge";
    public const string UnsupportedMedia = "unsupportedMedia";
    public const string RateLimited = "rateLimited";
    public const string AiUnavailable = "aiUnavailable";

    // Not (yet) listed in openapi.yaml; additive codes per its "unknown codes are generic errors" rule.
    /// <summary>GET /api/health/ready: a dependency is unreachable (not an AI outage).</summary>
    public const string Unavailable = "unavailable";
    /// <summary>Unhandled server error.</summary>
    public const string Internal = "internal";

    /// <summary>
    /// Fallback when an endpoint didn't set a code (validation, binding, status pages, exceptions).
    /// Status codes with more than one meaning must be set explicitly by the endpoint: 400 dpaRequired /
    /// realBrand / unknownZone, 409 notFinished (GET /api/rooms/{code}/report), 503 aiUnavailable (AI check).
    /// </summary>
    public static string ForStatus(int status) => status switch
    {
        400 => Invalid,
        401 or 403 => BadToken,
        404 => NotFound,
        409 => Duplicate,
        413 => TooLarge,
        415 => UnsupportedMedia,
        429 => RateLimited,
        503 => Unavailable,
        >= 500 => Internal,
        _ => Invalid,
    };
}
