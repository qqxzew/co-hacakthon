using Hacek.Api.Infrastructure.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Hacek.Api.Features.Admin;

internal static class AdminResults
{
    public static IResult NotFound() =>
        Problems.Create(StatusCodes.Status404NotFound, ProblemCodes.NotFound, "Položka neexistuje.");

    /// <summary>409 duplicate with an <c>errors</c> map on the key field, so the admin UI can mark it.</summary>
    public static IResult Duplicate(string field) =>
        TypedResults.Problem(detail: $"{field} je už použité.", statusCode: StatusCodes.Status409Conflict, title: "Položka už existuje.",
            extensions: new Dictionary<string, object?>
            {
                ["code"] = ProblemCodes.Duplicate,
                ["errors"] = new Dictionary<string, string[]> { [field] = [$"{field} je už použité."] },
            });

    public static IResult PathMismatch(string field) =>
        ContentErrors.Single(field, $"{field} v těle se musí rovnat {field} v adrese.");

    public static IResult BadQuery(string field) =>
        ContentErrors.Single(field, "Neznámá hodnota filtru.");

    /// <summary>SaveChanges for a create; a concurrent insert of the same key (Postgres unique violation 23505)
    /// becomes 409 instead of 500. Any other database error is rethrown (500 internal).</summary>
    public static async Task<bool> TryInsertAsync(DbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return false;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        for (Exception? inner = ex.InnerException; inner is not null; inner = inner.InnerException)
            if (inner is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                return true;
        return false;
    }
}
