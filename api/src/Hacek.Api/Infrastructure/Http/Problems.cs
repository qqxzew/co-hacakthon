using Microsoft.AspNetCore.Http.HttpResults;

namespace Hacek.Api.Infrastructure.Http;

public static class Problems
{
    /// <summary>A contract Problem (application/problem+json) with a machine <paramref name="code"/>.</summary>
    public static ProblemHttpResult Create(int status, string code, string title, string? detail = null) =>
        TypedResults.Problem(detail: detail, statusCode: status, title: title,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    /// <summary>Shapes every ProblemDetails the app writes: adds <c>code</c> if missing and strips
    /// per-request ids (contract: a Problem never carries traceId/instance).</summary>
    internal static void Shape(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        problem.Instance = null;
        problem.Extensions.Remove("traceId");
        problem.Extensions.Remove("requestId");
        problem.Extensions.Remove("exception");
        if (!problem.Extensions.ContainsKey("code"))
            problem.Extensions["code"] = ProblemCodes.ForStatus(problem.Status ?? context.HttpContext.Response.StatusCode);
    }
}
