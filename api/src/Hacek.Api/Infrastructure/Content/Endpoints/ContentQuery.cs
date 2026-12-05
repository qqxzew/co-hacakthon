// Owner: content. Shared helpers of the public content endpoints (GET /api/articles, /api/stats,
// /api/news, /api/faq). These endpoints serve approved content from the IContentCatalog snapshot only.

using System.Text.Json;
using Hacek.Api.Infrastructure.Http;

namespace Hacek.Api.Infrastructure.Content.Endpoints;

internal static class ContentQuery
{
    /// <summary>Strict: only the exact contract (camelCase) name, e.g. "easyMoney". Null/empty = no filter.</summary>
    public static bool TryParse<T>(string? value, out T? parsed) where T : struct, Enum
    {
        parsed = null;
        if (string.IsNullOrEmpty(value))
            return true;
        foreach (var candidate in Enum.GetValues<T>())
            if (JsonNamingPolicy.CamelCase.ConvertName(candidate.ToString()) == value)
            {
                parsed = candidate;
                return true;
            }
        return false;
    }

    /// <summary>400 Problem (code invalid) naming the bad query parameter.</summary>
    public static IResult Invalid(string field, string message) =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]> { [field] = [message] },
            title: "Neplatný požadavek",
            extensions: new Dictionary<string, object?> { ["code"] = ProblemCodes.Invalid });
}
