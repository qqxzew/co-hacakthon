using Hacek.Api.Infrastructure.Http;

namespace Hacek.Api.Features.Admin;

/// <summary>Collects validation errors (field path → messages) and the Problem code to report.
/// Code precedence: realBrand, then unknownZone, then invalid.</summary>
public sealed class ContentErrors
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);
    private readonly HashSet<string> _codes = new(StringComparer.Ordinal);

    public bool IsValid => _errors.Count == 0;

    public IReadOnlyDictionary<string, List<string>> Errors => _errors;

    public string Code =>
        _codes.Contains(ProblemCodes.RealBrand) ? ProblemCodes.RealBrand
        : _codes.Contains(ProblemCodes.UnknownZone) ? ProblemCodes.UnknownZone
        : ProblemCodes.Invalid;

    public void Add(string field, string message, string code = ProblemCodes.Invalid)
    {
        if (!_errors.TryGetValue(field, out var list))
            _errors[field] = list = [];
        if (!list.Contains(message))
            list.Add(message);
        _codes.Add(code);
    }

    public IResult ToProblem() => Problem(_errors.ToDictionary(e => e.Key, e => e.Value.ToArray()), Code);

    public static IResult Single(string field, string message, string code = ProblemCodes.Invalid) =>
        Problem(new Dictionary<string, string[]> { [field] = [message] }, code);

    private static IResult Problem(Dictionary<string, string[]> errors, string code) =>
        TypedResults.ValidationProblem(errors, title: "Neplatný obsah",
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
